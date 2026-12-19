using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Paging;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// Reads the run in flight and the runs that are over from the database
/// (<see cref="IRunMonitorStore"/>). Nothing here writes.
/// </summary>
public sealed class RunMonitorStore : IRunMonitorStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public RunMonitorStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<RunProgressResponse?> ReadCurrentAsync(CancellationToken cancellationToken)
    {
        // Serves: the filtered unique index ux_run_status holds the one run in progress.
        var run = await _context
            .Runs
            .AsNoTracking()
            .SingleOrDefaultAsync(stored => stored.Status == RunStatus.InProgress, cancellationToken)
            .ConfigureAwait(false);

        if (run is null)
        {
            return null;
        }

        var lookups = await _context
            .SearchRequests
            .AsNoTracking()
            .Where(request => request.RunId == run.Id)
            .ToDictionaryAsync(request => request.Id, request => request.Status, cancellationToken)
            .ConfigureAwait(false);
        var flightSets = await FlightSetCountsAsync([run.Id], cancellationToken).ConfigureAwait(false);
        var searches = await ReadSearchesAsync(run.Id, lookups, cancellationToken).ConfigureAwait(false);

        return new RunProgressResponse
        (
            run.Id,
            run.Trigger,
            run.StartedUtc,
            run.WorkerName,
            run.LastClaimUtc,
            ProgressOf(lookups.Values),
            ProgressOf(flightSets),
            searches
        );
    }



    /// <summary>
    /// The searches a run covers, each with the lookups it wants counted, in the order their work
    /// is handed out.
    /// </summary>
    private async Task<List<SearchProgressResponse>> ReadSearchesAsync
    (
        Guid runId,
        Dictionary<Guid, WorkStatus> lookups,
        CancellationToken cancellationToken
    )
    {
        var searches = await
            (
                from part in _context.MatrixRuns
                where part.RunId == runId && part.SkipReason == null
                join search in _context.SearchMatrices on part.SearchMatrixId equals search.Id
                join owner in _context.AppUsers on search.OwnerId equals owner.Oid
                select new
                {
                    PartId = part.Id,
                    SearchId = search.Id,
                    search.Name,
                    owner.DisplayName,
                    part.Stage,
                    search.RunOrder,
                    search.CreatedUtc,
                }
            )
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var partIds = searches
            .Select(search => search.PartId)
            .ToList();
        var wanted = await _context
            .SearchItems
            .AsNoTracking()
            .Where(item => partIds.Contains(item.MatrixRunId))
            .Select(item => new { item.MatrixRunId, item.SearchRequestId })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return searches
            .OrderByDescending(search => search.RunOrder)
            .ThenBy(search => search.CreatedUtc)
            .ThenBy(search => search.SearchId)
            .Select
            (
                search => new SearchProgressResponse
                (
                    search.SearchId,
                    search.Name,
                    search.DisplayName,
                    search.Stage,
                    ProgressOf
                    (
                        wanted
                            .Where(item => item.MatrixRunId == search.PartId)
                            .Select(item => lookups[item.SearchRequestId])
                    ),
                    search.RunOrder
                )
            )
            .ToList();
    }



    /// <inheritdoc />
    /// <exception cref="FormatException">The cursor's sort value is not an instant.</exception>
    public async Task<Page<PastRun>> ListHistoryAsync(PageQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var over = _context
            .Runs
            .AsNoTracking()
            .Where(run => run.Status != RunStatus.InProgress);

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await over.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of the history in the order runs were created. It uses the index on
        // run (started_utc, id), where the id breaks the ties.
        var runs = await Keyset
            .FromCursor(over, query, run => run.StartedUtc, run => run.Id, InstantOf)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var past = await CountedAsync(runs, cancellationToken).ConfigureAwait(false);

        return PageSlice.Of(query, past, total, run => (RunLists.SortValueOf(run.StartedUtc), run.Id));
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<PastRun>> ListTimedAsync(int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        // Serves: the latest runs first by run (started_utc, id), as the history orders them; the
        // work a run did is found by the indexes of search_request and flight_set that lead with run_id.
        var runs = await _context
            .Runs
            .AsNoTracking()
            .Where
            (
                run => run.Status != RunStatus.InProgress
                    && run.FinishedUtc != null
                    && (_context.SearchRequests.Any(request => request.RunId == run.Id && request.Status != WorkStatus.Pending)
                        || _context.FlightSets.Any(flights => flights.RunId == run.Id && flights.Status != WorkStatus.Pending))
            )
            .OrderByDescending(run => run.StartedUtc)
            .ThenByDescending(run => run.Id)
            .Take(count)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return await CountedAsync(runs, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>The runs with their work and digests counted, in the order given.</summary>
    private async Task<List<PastRun>> CountedAsync(List<Run> runs, CancellationToken cancellationToken)
    {
        var runIds = runs
            .Select(run => run.Id)
            .ToList();

        var lookups = await LookupCountsAsync(runIds, cancellationToken).ConfigureAwait(false);
        var flightSets = await FlightSetCountsAsync(runIds, cancellationToken).ConfigureAwait(false);
        var deliveries = await DeliveryCountsAsync(runIds, cancellationToken).ConfigureAwait(false);

        return runs
            .Select
            (
                run => new PastRun
                (
                    run.Id,
                    run.Trigger,
                    run.Status,
                    run.StartedUtc,
                    run.ResumedUtc,
                    run.FinishedUtc,
                    run.WorkedSecondsBeforeResume,
                    run.AbortReason,
                    ProgressOf(lookups.Where(count => count.RunId == run.Id)),
                    ProgressOf(flightSets.Where(count => count.RunId == run.Id)),
                    deliveries
                        .Where(row => row.RunId == run.Id && row.Status == DeliveryStatus.Sent)
                        .Sum(row => row.Count),
                    deliveries
                        .Where(row => row.RunId == run.Id && row.Status == DeliveryStatus.Failed)
                        .Sum(row => row.Count)
                )
            )
            .ToList();
    }



    private Task<List<StatusCount>> LookupCountsAsync(List<Guid> runIds, CancellationToken cancellationToken)
    {
        return _context
            .SearchRequests
            .Where(request => runIds.Contains(request.RunId))
            .GroupBy(request => new { request.RunId, request.Status })
            .Select(same => new StatusCount(same.Key.RunId, same.Key.Status, same.Count()))
            .ToListAsync(cancellationToken);
    }



    private Task<List<StatusCount>> FlightSetCountsAsync(List<Guid> runIds, CancellationToken cancellationToken)
    {
        return _context
            .FlightSets
            .Where(flights => runIds.Contains(flights.RunId))
            .GroupBy(flights => new { flights.RunId, flights.Status })
            .Select(same => new StatusCount(same.Key.RunId, same.Key.Status, same.Count()))
            .ToListAsync(cancellationToken);
    }



    private Task<List<DeliveryCount>> DeliveryCountsAsync(List<Guid> runIds, CancellationToken cancellationToken)
    {
        var counts =
            from delivery in _context.DigestDeliveries
            join part in _context.MatrixRuns on delivery.MatrixRunId equals part.Id
            where runIds.Contains(part.RunId)
            group delivery by new { part.RunId, delivery.Status } into same
            select new DeliveryCount(same.Key.RunId, same.Key.Status, same.Count());

        return counts.ToListAsync(cancellationToken);
    }



    private static DateTimeOffset InstantOf(string sortValue)
    {
        return RunLists.TryReadSortValue(sortValue, out var instant)
            ? instant
            : throw new FormatException("The cursor's sort value is not an instant.");
    }



    private static WorkProgress ProgressOf(IEnumerable<WorkStatus> statuses)
    {
        return ProgressOf(statuses.Select(status => new StatusCount(Guid.Empty, status, 1)));
    }



    /// <summary>
    /// How far a kind of work has come: a piece still pending is not done; a piece that failed is
    /// done and failed; a piece the site does not offer is done and has not failed (ADR 0017 §9).
    /// </summary>
    private static WorkProgress ProgressOf(IEnumerable<StatusCount> counts)
    {
        var list = counts.ToList();

        return new WorkProgress
        (
            list
                .Where(count => count.Status != WorkStatus.Pending)
                .Sum(count => count.Count),
            list.Sum(count => count.Count),
            list
                .Where(count => count.Status == WorkStatus.Failed)
                .Sum(count => count.Count)
        );
    }



    private sealed record StatusCount(Guid RunId, WorkStatus Status, int Count);



    private sealed record DeliveryCount(Guid RunId, DeliveryStatus Status, int Count);



    /// <inheritdoc />
    public async Task<LastWorker?> ReadLastWorkerAsync(CancellationToken cancellationToken)
    {
        var last = await _context
            .Runs
            .AsNoTracking()
            .Where(run => run.WorkerName != null && run.LastClaimUtc != null)
            .OrderByDescending(run => run.LastClaimUtc)
            .Select(run => new { run.WorkerName, run.WorkerBuildVersion, run.LastClaimUtc })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return last is null
            ? null
            : new LastWorker(last.WorkerName!, last.WorkerBuildVersion, last.LastClaimUtc!.Value);
    }
}
