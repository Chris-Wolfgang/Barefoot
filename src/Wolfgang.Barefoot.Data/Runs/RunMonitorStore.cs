using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// Reads the run in flight from the database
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



    private Task<List<StatusCount>> FlightSetCountsAsync(List<Guid> runIds, CancellationToken cancellationToken)
    {
        return _context
            .FlightSets
            .Where(flights => runIds.Contains(flights.RunId))
            .GroupBy(flights => new { flights.RunId, flights.Status })
            .Select(same => new StatusCount(same.Key.RunId, same.Key.Status, same.Count()))
            .ToListAsync(cancellationToken);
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
}
