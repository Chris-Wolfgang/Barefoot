using System.Net;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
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
/// next month. Any other failure is the page's own and reaches the layout's error boundary.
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

    private readonly CancellationTokenSource _stop = new();

    private ITimer? _ticker;

    private DateTimeOffset _startedAt;

    private bool _loaded;

    private DateTimeOffset? _resetsAtUtc;



    /// <summary>The page's calls to the API. It is run again until it ends without a readiness <c>503</c>.</summary>
    [Parameter]
    [EditorRequired]
    public Func<CancellationToken, Task> Load { get; set; } = null!;



    /// <summary>The page, shown once <see cref="Load"/> has ended.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }



    [Inject]
    private TimeProvider Clock { get; set; } = null!;



    private TimeSpan Elapsed => Clock.GetUtcNow() - _startedAt;



    /// <summary>Whether the calls have run for <see cref="Grace"/>; asked only while they run.</summary>
    private bool IsWarmingUp => Elapsed >= Grace;



    /// <summary>Stops the waits and the timer, so nothing runs after the page is left.</summary>
    public void Dispose()
    {
        _stop.Cancel();

        // Stryker disable once Statement : the renderer drops what the timer of a disposed component asks for; disposing it only frees it sooner, which no test can see.
        _ticker?.Dispose();

        // Stryker disable once Statement : a source with no timer holds nothing to free, so disposing it changes nothing a test can see.
        _stop.Dispose();
    }



    /// <inheritdoc />
    protected override Task OnInitializedAsync()
    {
        return LoadAsync();
    }



    private async Task LoadAsync()
    {
        _loaded = false;
        _resetsAtUtc = null;
        _startedAt = Clock.GetUtcNow();
        _ticker = Clock.CreateTimer(Refresh, state: null, Grace, Tick);

        try
        {
            _resetsAtUtc = await LoadUntilReadyAsync(_stop.Token).ConfigureAwait(true);
            _loaded = _resetsAtUtc is null;
        }
        finally
        {
            _ticker.Dispose();
        }
    }



    /// <summary>Redraws the page on the timer's tick, so the time waited counts up.</summary>
    /// <param name="state">Unused: the timer is made with none.</param>
    private void Refresh(object? state)
    {
        _ = InvokeAsync(StateHasChanged);
    }



    /// <summary>Runs <see cref="Load"/> until it ends; the reset instant when the allowance is used up, otherwise <see langword="null"/>.</summary>
    private async Task<DateTimeOffset?> LoadUntilReadyAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await Load(cancellationToken).ConfigureAwait(true);

                return null;
            }
            catch (ApiCallException answer) when (Is(answer, DatabaseErrors.Waking))
            {
                await Task
                    .Delay(RetryInterval, Clock, cancellationToken)
                    .ConfigureAwait(true);
            }
            catch (ApiCallException answer) when (Is(answer, DatabaseErrors.QuotaExhausted))
            {
                return answer.RetryAt ?? FreeAllowance.ResetsAtUtc(Clock.GetUtcNow());
            }
        }
    }



    private static bool Is(ApiCallException answer, ErrorCode code)
    {
        return answer.Status == HttpStatusCode.ServiceUnavailable
            && string.Equals(answer.Problem?.Code, code.Name, StringComparison.Ordinal);
    }
}
