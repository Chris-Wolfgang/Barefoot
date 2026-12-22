using System.Net;
using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Components.Pages;

/// <summary>
/// The card of the run in flight on the Admin's Runs page, above the History (DESIGN §12, Runs;
/// Barefoot#117): room lookups and flight sets done of total, each search's stage, and when the scraper
/// last claimed work. It never starts a run: runs are started by the scraper on the home machine.
/// </summary>
/// <remarks>
/// While its last load showed a run in progress, the card asks again every
/// <see cref="RunInFlightText.RefreshInterval"/>. A load that shows no run, or fails, stops that: every
/// query keeps the serverless database awake (ADR 0001), so an idle page asks nothing more. The card
/// loads on its own, beside the History, so a refresh never reloads the list.
/// </remarks>
public sealed partial class CurrentRunCard : IDisposable
{
    private ApiLoad _load = null!;

    private RunProgressResponse? _run;

    private ApiCallException? _failure;

    private bool _isLoaded;

    /// <summary>When the shown run was loaded: the "so far" and "ago" are counted to it.</summary>
    private DateTimeOffset _loadedAt;

    /// <summary>The wait for the next refresh, while one is due.</summary>
    private ITimer? _refresh;

    private bool _isLeft;



    [Inject]
    private ApiClient.ApiClient Api { get; set; } = null!;



    [Inject]
    private TimeProvider Clock { get; set; } = null!;



    /// <summary>Stops the wait for the next refresh, so nothing is asked after the page is left.</summary>
    public void Dispose()
    {
        // Stryker disable once Boolean : disposing the timer alone already stops the refresh; the flag covers a load still in flight.
        _isLeft = true;

        // Stryker disable once Statement : the flag alone already stops the refresh; disposing frees the timer sooner, which no test can see.
        _refresh?.Dispose();
    }



    private Task RetryAsync()
    {
        _failure = null;
        _isLoaded = false;

        return _load.ReloadAsync();
    }



    /// <summary>
    /// Asks the API for the run in flight. <see cref="ApiLoad"/> runs it, first once the circuit is up,
    /// so a prerender never queries the API (ADR 0001). A refresh keeps the card shown until the answer
    /// comes, so it does not flicker.
    /// </summary>
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        RunProgressResponse? run = null;
        ApiCallException? failure = null;

        try
        {
            run = await Api.RunMonitor.GetCurrentAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (ApiCallException answer) when (IsShownHere(answer))
        {
            failure = answer;
        }

        // The answer may have come in just before a newer request started.
        // Stryker disable once Statement : only a race between two loads reaches it, which no test can order.
        cancellationToken.ThrowIfCancellationRequested();
        _run = run;
        _failure = failure;
        _isLoaded = true;
        _loadedAt = Clock.GetUtcNow();

        if (run is not null && !_isLeft)
        {
            _refresh = Clock.CreateTimer(Refresh, state: null, RunInFlightText.RefreshInterval, Timeout.InfiniteTimeSpan);
        }
    }



    /// <summary>
    /// Loads again when the wait is over. What the load throws, a sign-in that is over among it, goes to
    /// the layout as it would from the first load.
    /// </summary>
    /// <param name="state">Unused: the timer is made with none.</param>
    private void Refresh(object? state)
    {
        _ = InvokeAsync(ReloadForRefreshAsync);
    }



    private async Task ReloadForRefreshAsync()
    {
        if (_isLeft)
        {
            // Stryker disable once Statement : only a timer that fired as the page was left reaches it, which no test can order.
            return;
        }

        try
        {
            await _load.ReloadAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await DispatchExceptionAsync(exception).ConfigureAwait(true);
        }
    }



    /// <summary>
    /// Whether an answer is shown in the page's Failed state. One that is not goes on: a database that
    /// is not ready to <see cref="ApiLoad"/>, anything else to the layout's error boundary.
    /// </summary>
    private static bool IsShownHere(ApiCallException answer)
    {
        // A 401 means the sign-in is over: the layout sends the person to sign in again.
        return answer.Status != HttpStatusCode.Unauthorized && !ApiLoad.Handles(answer);
    }
}
