using System.Net;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Web.Components.Readiness;

/// <summary>
/// Runs a page's calls to the API and shows the page once they are done, or, while the database is
/// not ready, the readiness state in its place (ADR 0001 §2–§3, ADR 0008 §11). Every page that reads
/// through the API wraps its content in it, so no page handles readiness itself.
/// </summary>
/// <remarks>
/// <para>
/// While the calls have not finished after <see cref="Grace"/>, it shows "Warming up. Please wait…"
/// with the time waited so far. The client already sends a call again while the database resumes;
/// when its budget is spent and the API still answers <c>database.waking</c>, this waits
/// <see cref="RetryInterval"/> and runs the calls again, so the page opens by itself once the
/// database is ready.
/// </para>
/// <para>
/// When the API answers <c>database.quota_exhausted</c>, it shows <see cref="AllowanceUsedUp"/> at the
/// instant of the answer's <c>Retry-After</c> header, or, when the answer named none, the first of the
/// next month. When it answers <c>database.unavailable</c>, it shows <see cref="DatabaseUnavailable"/>
/// with what the API said. Any other failure is the page's own (<see cref="Handles"/>): one the page
/// does not catch reaches the layout's error boundary.
/// </para>
/// <para>
/// The calls run once the page is interactive, never while it is prerendered: a prerender would query
/// the API once more for a page the circuit loads again, and every query keeps the database awake
/// (ADR 0001).
/// </para>
/// <para>
/// A page that loads again, for another page of a list or to retry, calls <see cref="ReloadAsync"/>.
/// The newest run wins: it cancels the one before it, whose answer no longer decides what is shown.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// &lt;ApiLoad Load="LoadAsync"&gt;
///     &lt;p&gt;@_searches.Count searches&lt;/p&gt;
/// &lt;/ApiLoad&gt;
/// </code>
/// </example>
public sealed partial class ApiLoad : IDisposable
{
    /// <summary>How long the calls may take before "Warming up" is shown: <c>WarmUpGraceSeconds</c> of ADR 0001 §1.</summary>
    internal static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

    /// <summary>How long it waits before running the calls again after the API answered <c>database.waking</c>.</summary>
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    /// <summary>What the API says while the database resumes (docs/API-CONVENTIONS.md, Readiness).</summary>
    internal static readonly string WarmingUpText = DatabaseErrors.Waking.Template;

    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    private CancellationTokenSource _run = new();

    private ITimer? _ticker;

    /// <summary>When the calls started, or <see langword="null"/> before they have.</summary>
    private DateTimeOffset? _startedAt;

    private bool _loaded;

    private DateTimeOffset? _resetsAtUtc;

    private ProblemResponse? _unavailable;



    /// <summary>
    /// The page's calls to the API. It is run again while the API answers <c>database.waking</c>. Its
    /// token is cancelled when a newer run starts or the page is left.
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Func<CancellationToken, Task> Load { get; set; } = null!;



    /// <summary>The page, shown once <see cref="Load"/> has ended.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }



    /// <summary>
    /// Whether the page is shown from the start, until <see cref="Grace"/> has passed: for a page that
    /// says itself that it is loading. Otherwise nothing is shown until then.
    /// </summary>
    [Parameter]
    public bool ShowsPageWhileLoading { get; set; }



    [Inject]
    private TimeProvider Clock { get; set; } = null!;



    private TimeSpan Elapsed => Clock.GetUtcNow() - _startedAt.GetValueOrDefault();



    /// <summary>Whether the calls have run for <see cref="Grace"/>; asked only until they end.</summary>
    private bool IsWarmingUp => _startedAt is not null && Elapsed >= Grace;



    /// <summary>
    /// Whether an answer is a readiness state shown here in place of the page. A page that shows the
    /// API's other answers itself leaves these alone.
    /// </summary>
    /// <param name="answer">What a call threw.</param>
    public static bool Handles(ApiCallException answer)
    {
        ArgumentNullException.ThrowIfNull(answer);

        return Is(answer, DatabaseErrors.Waking)
            || Is(answer, DatabaseErrors.QuotaExhausted)
            || Is(answer, DatabaseErrors.Unavailable);
    }



    /// <summary>
    /// Runs <see cref="Load"/> again, with the same readiness states as the first time. A run that has
    /// not ended is cancelled and its outcome dropped.
    /// </summary>
    public async Task ReloadAsync()
    {
        var run = LoadAsync();
        StateHasChanged();

        await run.ConfigureAwait(true);
        StateHasChanged();
    }



    /// <summary>Stops the waits and the timer, so nothing runs after the page is left.</summary>
    public void Dispose()
    {
        _run.Cancel();

        // Stryker disable once Statement : the renderer drops what the timer of a disposed component asks for; disposing it only frees it sooner, which no test can see.
        _ticker?.Dispose();

        // Stryker disable once Statement : a source with no timer holds nothing to free, so disposing it changes nothing a test can see.
        _run.Dispose();
    }



    /// <inheritdoc />
    protected override Task OnAfterRenderAsync(bool firstRender)
    {
        return firstRender
            ? ReloadAsync()
            : Task.CompletedTask;
    }



    private async Task LoadAsync()
    {
        var token = Supersede();

        _loaded = false;
        _resetsAtUtc = null;
        _unavailable = null;
        _startedAt = Clock.GetUtcNow();

        var ticker = Clock.CreateTimer(Refresh, state: null, Grace, Tick);
        _ticker = ticker;

        try
        {
            await LoadUntilReadyAsync(token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer run decides what is shown, or the page was left.
        }
        finally
        {
            ticker.Dispose();
        }
    }



    /// <summary>Cancels the run before this one; the token of the new one.</summary>
    private CancellationToken Supersede()
    {
        _run.Cancel();

        // Stryker disable once Statement : a source with no timer holds nothing to free, so disposing it changes nothing a test can see.
        _run.Dispose();
        _run = new CancellationTokenSource();

        return _run.Token;
    }



    /// <summary>Redraws the page on the timer's tick, so the time waited counts up.</summary>
    /// <param name="state">Unused: the timer is made with none.</param>
    private void Refresh(object? state)
    {
        _ = InvokeAsync(StateHasChanged);
    }



    /// <summary>
    /// Runs <see cref="Load"/> until it ends or the API answers with a readiness state that does not
    /// pass by itself, and keeps what to show for it.
    /// </summary>
    private async Task LoadUntilReadyAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await Load(cancellationToken).ConfigureAwait(true);
                cancellationToken.ThrowIfCancellationRequested();
                _loaded = true;

                return;
            }
            catch (ApiCallException answer) when (Handles(answer))
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!Is(answer, DatabaseErrors.Waking))
                {
                    ShowInPlaceOfThePage(answer);

                    return;
                }
            }

            await Task
                .Delay(RetryInterval, Clock, cancellationToken)
                .ConfigureAwait(true);
        }
    }



    private void ShowInPlaceOfThePage(ApiCallException answer)
    {
        if (Is(answer, DatabaseErrors.QuotaExhausted))
        {
            _resetsAtUtc = answer.RetryAt ?? FreeAllowance.ResetsAtUtc(Clock.GetUtcNow());
        }
        else
        {
            _unavailable = answer.Problem;
        }
    }



    private static bool Is(ApiCallException answer, ErrorCode code)
    {
        return answer.Status == HttpStatusCode.ServiceUnavailable
            && string.Equals(answer.Problem?.Code, code.Name, StringComparison.Ordinal);
    }
}
