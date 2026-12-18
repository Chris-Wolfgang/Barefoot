using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Ends a run with an honest outcome (Barefoot#80; DESIGN §5): the worker finishes it, or aborts it
/// when its circuit breaker trips. Either way the run and each search in it end as Complete,
/// Incomplete or Failed, derived from where the work stands (<see cref="RunOutcome"/>).
/// </summary>
public sealed class RunEnding
{
    private readonly IRunStore _store;

    private readonly ISettings _settings;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The runs.</param>
    /// <param name="settings">The settings.</param>
    /// <param name="clock">The clock.</param>
    public RunEnding
    (
        IRunStore store,
        ISettings settings,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _settings = settings;
        _clock = clock;
    }



    /// <summary>
    /// Ends the run. Its status is derived from what was and was not done.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such run.
    /// <see cref="RunErrors.NotInProgress"/>: the run is already finished.
    /// </exception>
    public async Task<RunResponse> FinishAsync(Guid runId, CancellationToken cancellationToken)
    {
        var (status, work) = await CloseAsync(runId, abortReason: null, abortKind: null, cancellationToken).ConfigureAwait(false);

        var delay = await _settings
            .GetAsync(RunSettings.PolitenessDelayMs, cancellationToken)
            .ConfigureAwait(false);
        var jitter = await _settings
            .GetAsync(RunSettings.PolitenessJitterMs, cancellationToken)
            .ConfigureAwait(false);

        return new RunResponse
        (
            runId,
            status,
            work.CoveredSearchIds,
            new WorkerSettings(delay, jitter)
        );
    }



    /// <summary>
    /// Records that the worker stopped the run. The run ends with the outcome of what was done so
    /// far; what is left waits for a resume.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="request">
    /// Why the worker stopped, and what kind of trouble it was. A kind this build does not know is
    /// stored as none.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentException">The request gives no reason.</exception>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such run.
    /// <see cref="RunErrors.NotInProgress"/>: the run is already finished.
    /// </exception>
    public Task AbortAsync
    (
        Guid runId,
        AbortRunRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ArgumentException("An abort needs a reason.", nameof(request));
        }

        // A kind this build does not know is kept as "could not tell", so the Editor's note falls back.
        var kind = request.Kind is { } given && Enum.IsDefined(given) ? given : (AbortKind?)null;

        return CloseAsync(runId, RunText.Within(request.Reason, RunText.MaxAbortReasonLength), kind, cancellationToken);
    }



    /// <summary>
    /// Ends a run that is in progress, and says how it ended and where its work stood.
    /// </summary>
    /// <exception cref="ErrorCodeException">There is no such run, or the run is already finished.</exception>
    private async Task<(RunStatus Status, RunWork Work)> CloseAsync
    (
        Guid runId,
        string? abortReason,
        AbortKind? abortKind,
        CancellationToken cancellationToken
    )
    {
        var current = await _store
            .ReadStatusAsync(runId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.NotFound, runId);

        if (current != RunStatus.InProgress)
        {
            throw new ErrorCodeException(RunErrors.NotInProgress, runId);
        }

        var work = await _store
            .ReadWorkAsync(runId, cancellationToken)
            .ConfigureAwait(false);
        var status = RunOutcome.Of(work.Work);

        await _store
            .CloseAsync
            (
                new RunClosure
                {
                    RunId = runId,
                    Status = status,
                    FinishedUtc = _clock.GetUtcNow(),
                    AbortReason = abortReason,
                    AbortKind = abortKind,
                    Outcomes = OutcomesOf(work),
                },
                cancellationToken
            )
            .ConfigureAwait(false);

        return (status, work);
    }



    /// <summary>
    /// The outcome of every search of the run. A search with nothing done, which includes a search
    /// the run left out, is Failed.
    /// </summary>
    private static Dictionary<Guid, RunStatus> OutcomesOf(RunWork work)
    {
        var derived = RunOutcome.BySearch(work.Wanted.Select(wanted => new WantedLookup(wanted.SearchId, wanted.Status)));

        return work
            .CoveredSearchIds
            .Concat(work.SkippedSearchIds)
            .ToDictionary(search => search, search => derived.GetValueOrDefault(search, RunStatus.Failed));
    }
}
