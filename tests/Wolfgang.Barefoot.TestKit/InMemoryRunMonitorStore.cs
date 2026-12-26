using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The run in flight and the runs that are over, held in memory, for tests of the service that
/// reads them. It gives every past run it holds as one page and records the query it was asked.
/// </summary>
public sealed class InMemoryRunMonitorStore : IRunMonitorStore
{
    private readonly List<PastRun> _history = [];



    /// <summary>The run in progress, or <see langword="null"/> when there is none.</summary>
    public RunProgressResponse? Current { get; set; }



    /// <summary>The worker that last claimed work, or <see langword="null"/> when none has.</summary>
    public LastWorker? LastWorker { get; set; }



    /// <summary>The query the history was last read with, or <see langword="null"/> when it never was.</summary>
    public PageQuery? LastQuery { get; private set; }



    /// <summary>
    /// How many timed runs were last asked for, or <see langword="null"/> when they never were.
    /// </summary>
    public int? LastTimedCount { get; private set; }



    /// <summary>
    /// Adds a run that is over to the history, after those added before it.
    /// </summary>
    /// <param name="run">The run.</param>
    public void Hold(PastRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        _history.Add(run);
    }



    /// <inheritdoc />
    public Task<RunProgressResponse?> ReadCurrentAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Current);
    }



    /// <inheritdoc />
    public Task<Page<PastRun>> ListHistoryAsync(PageQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        LastQuery = query;

        return Task.FromResult(new Page<PastRun>([.. _history], NextCursor: null, PreviousCursor: null, 0, _history.Count));
    }



    /// <inheritdoc />
    /// <remarks>
    /// Gives the held runs that have a finish and did some work, latest first by start and then by
    /// id (as the real store orders them), as many as asked for.
    /// </remarks>
    public Task<IReadOnlyList<PastRun>> ListTimedAsync(int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        cancellationToken.ThrowIfCancellationRequested();

        LastTimedCount = count;

        IReadOnlyList<PastRun> timed = _history
            .Where(run => run.FinishedUtc is not null && run.Lookups.DoneCount + run.FlightSets.DoneCount > 0)
            .OrderByDescending(run => run.StartedUtc)
            .ThenByDescending(run => run.Id)
            .Take(count)
            .ToList();

        return Task.FromResult(timed);
    }



    /// <inheritdoc />
    public Task<LastWorker?> ReadLastWorkerAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(LastWorker);
    }
}
