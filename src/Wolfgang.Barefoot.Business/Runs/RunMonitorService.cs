using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Reads the run in flight and the history of runs for the Admin's Runs page (DESIGN §12). Who may
/// call it is decided by the permission the endpoint declares.
/// </summary>
public sealed class RunMonitorService : IRunMonitorService
{
    private const int SecondsPerMinute = 60;

    private readonly IRunMonitorStore _store;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads the runs.</param>
    public RunMonitorService(IRunMonitorStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
    }



    /// <inheritdoc />
    public Task<RunProgressResponse?> GetCurrentAsync(CancellationToken cancellationToken)
    {
        return _store.ReadCurrentAsync(cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public async Task<Page<RunHistoryResponse>> ListHistoryAsync
    (
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        if (!PageQuery.TryResolve(page, RunLists.Fields, RunLists.Latest, out var query)
            || (query.Cursor is { } cursor && !RunLists.TryReadSortValue(cursor.SortValue, out _)))
        {
            throw new ErrorCodeException(PageErrors.Malformed);
        }

        var past = await _store
            .ListHistoryAsync(query, cancellationToken)
            .ConfigureAwait(false);

        return new Page<RunHistoryResponse>
        (
            past
                .Items
                .Select(HistoryOf)
                .ToList(),
            past.NextCursor,
            past.PreviousCursor,
            past.FirstItemIndex,
            past.TotalCount
        );
    }



    /// <summary>
    /// The row of the history for a run that is over. The run's time is every stretch the worker
    /// was at it: the time before the last resume, and the time from the last resume (or the start)
    /// to the finish.
    /// </summary>
    /// <param name="run">The run.</param>
    internal static RunHistoryResponse HistoryOf(PastRun run)
    {
        var workedSeconds = WorkedSecondsOf(run);
        var doneCount = DoneCountOf(run);

        return new RunHistoryResponse
        (
            run.Id,
            run.Trigger,
            run.StartedUtc,
            run.ResumedUtc,
            run.Status,
            workedSeconds is { } minutesOf
                ? (int)Math.Round((decimal)minutesOf / SecondsPerMinute, MidpointRounding.AwayFromZero)
                : null,
            run.Lookups,
            run.FlightSets,
            run.SentDigestCount,
            run.FailedDigestCount,
            workedSeconds is { } seconds && doneCount > 0
                ? Math.Round((decimal)seconds / doneCount, 1, MidpointRounding.AwayFromZero)
                : null,
            run.AbortReason
        );
    }



    /// <summary>
    /// The seconds the worker was at a run: the time before the last resume, and the time from the
    /// last resume (or the start) to the finish; <see langword="null"/> while it has no finish.
    /// </summary>
    /// <param name="run">The run.</param>
    internal static int? WorkedSecondsOf(PastRun run)
    {
        return run.FinishedUtc is { } finished
            ? run.WorkedSecondsBeforeResume + Math.Max(0, (int)(finished - (run.ResumedUtc ?? run.StartedUtc)).TotalSeconds)
            : null;
    }



    /// <summary>The lookups and flight sets a run did.</summary>
    /// <param name="run">The run.</param>
    internal static int DoneCountOf(PastRun run)
    {
        return run.Lookups.DoneCount + run.FlightSets.DoneCount;
    }
}
