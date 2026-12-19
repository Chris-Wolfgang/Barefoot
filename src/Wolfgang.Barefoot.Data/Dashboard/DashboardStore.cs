using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Dashboard;

/// <summary>
/// Reads what a person's Dashboard is built from out of the database (<see cref="IDashboardStore"/>).
/// Nothing here writes.
/// </summary>
public sealed class DashboardStore : IDashboardStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public DashboardStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<DashboardStrip> ReadStripAsync(Guid personId, CancellationToken cancellationToken)
    {
        var active = await _context
            .SearchMatrices
            .AsNoTracking()
            .CountAsync(search => search.OwnerId == personId && search.Status == SearchStatus.Active, cancellationToken)
            .ConfigureAwait(false);
        var lastSearched = await
            (
                from part in _context.MatrixRuns
                where part.SkipReason == null
                join search in _context.SearchMatrices on part.SearchMatrixId equals search.Id
                where search.OwnerId == personId
                join run in _context.Runs on part.RunId equals run.Id
                orderby run.StartedUtc descending
                select (DateTimeOffset?)run.StartedUtc
            )
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        var lastDigest = await SentTo(personId)
            .OrderByDescending(delivery => delivery.SentUtc)
            .Select(delivery => delivery.SentUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return new DashboardStrip(active, lastSearched, lastDigest);
    }



    /// <inheritdoc />
    public async Task<SentDigest?> ReadLatestDigestAsync(Guid personId, CancellationToken cancellationToken)
    {
        var latest = await SentTo(personId)
            .OrderByDescending(delivery => delivery.SentUtc)
            .ThenByDescending(delivery => delivery.Id)
            .Select(delivery => new { delivery.Id, delivery.MatrixRunId, delivery.SentUtc })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return latest is null
            ? null
            : new SentDigest(latest.Id, latest.MatrixRunId, latest.SentUtc.GetValueOrDefault());
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<SearchRunFacts>> ReadRecentAsync
    (
        Guid personId,
        int runCount,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(runCount);

        var runIds = await
            (
                from part in _context.MatrixRuns
                join search in _context.SearchMatrices on part.SearchMatrixId equals search.Id
                where search.OwnerId == personId
                join run in _context.Runs on part.RunId equals run.Id
                select new { run.Id, run.StartedUtc }
            )
            .Distinct()
            .OrderByDescending(run => run.StartedUtc)
            .ThenByDescending(run => run.Id)
            .Take(runCount)
            .Select(run => run.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var parts = await ReadPartsAsync(personId, runIds, cancellationToken).ConfigureAwait(false);
        var partIds = parts
            .Select(part => part.SearchRunId)
            .ToList();
        var lookups = await ReadLookupsAsync(partIds, cancellationToken).ConfigureAwait(false);
        var digests = await SentTo(personId)
            .Where(delivery => partIds.Contains(delivery.MatrixRunId))
            .Select(delivery => new { delivery.MatrixRunId, delivery.SentUtc })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return parts
            .Select
            (
                part => Counted(part, lookups) with
                {
                    DigestSentUtc = digests
                        .Where(digest => digest.MatrixRunId == part.SearchRunId)
                        .Max(digest => digest.SentUtc),
                }
            )
            .ToList();
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<SearchRunFacts>> ReadLatestAsync
    (
        IReadOnlyCollection<Guid> searchIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(searchIds);

        var ids = searchIds.ToList();
        // One row for each search: its part of the run that started last (ix_matrix_run_search_matrix_id).
        // Stryker disable once Linq : the subquery always holds the part itself, so First and FirstOrDefault translate to the same TOP 1 and answer alike.
        var latest = _context
            .MatrixRuns
            .Where
            (
                part => ids.Contains(part.SearchMatrixId)
                    && part.RunId == _context
                        .MatrixRuns
                        .Where(other => other.SearchMatrixId == part.SearchMatrixId)
                        .Join(_context.Runs, other => other.RunId, run => run.Id, (_, run) => run)
                        .OrderByDescending(run => run.StartedUtc)
                        .ThenByDescending(run => run.Id)
                        .Select(run => run.Id)
                        .First()
            );
        var parts = await FactsOf(latest)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var partIds = parts
            .Select(part => part.SearchRunId)
            .ToList();
        var lookups = await ReadLookupsAsync(partIds, cancellationToken).ConfigureAwait(false);

        return parts
            .Select(part => Counted(part, lookups))
            .ToList();
    }



    /// <summary>
    /// A part of a run with its lookups counted.
    /// </summary>
    private static SearchRunFacts Counted(SearchRunFacts part, List<PartLookup> lookups)
    {
        var wanted = lookups
            .Where(lookup => lookup.PartId == part.SearchRunId)
            .ToList();

        return part with
        {
            LookupCount = wanted.Count,
            DoneLookupCount = wanted.Count(lookup => lookup.Status != WorkStatus.Pending),
            FailedLookupCount = wanted.Count(lookup => lookup.Status == WorkStatus.Failed),
            LastCapturedUtc = wanted.Max(lookup => lookup.CapturedUtc),
        };
    }



    /// <summary>
    /// The person's searches on the runs, the latest run first and, within a run, by search name;
    /// with no lookups counted yet.
    /// </summary>
    private async Task<List<SearchRunFacts>> ReadPartsAsync
    (
        Guid personId,
        List<Guid> runIds,
        CancellationToken cancellationToken
    )
    {
        var parts = await FactsOf
            (
                from part in _context.MatrixRuns
                where runIds.Contains(part.RunId)
                join search in _context.SearchMatrices on part.SearchMatrixId equals search.Id
                where search.OwnerId == personId
                select part
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return parts
            .OrderByDescending(part => part.RunStartedUtc)
            .ThenByDescending(part => part.RunId)
            // A person's search names are unique (ux on owner and normalized name), so the name settles it.
            .ThenBy(part => part.SearchName, StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// The parts of runs as stored, with their search and run; with no lookups counted yet.
    /// </summary>
    private IQueryable<SearchRunFacts> FactsOf(IQueryable<MatrixRun> parts)
    {
        return
            (
                from part in parts
                join search in _context.SearchMatrices on part.SearchMatrixId equals search.Id
                join run in _context.Runs on part.RunId equals run.Id
                select new SearchRunFacts
                {
                    SearchId = search.Id,
                    SearchName = search.Name,
                    NightCount = search.NightCount,
                    AdultCount = search.AdultCount,
                    ChildCount = search.ChildCount,
                    InfantCount = search.InfantCount,
                    IncludeFlights = search.IncludeFlights,
                    RunId = run.Id,
                    SearchRunId = part.Id,
                    RunStartedUtc = run.StartedUtc,
                    Outcome = part.Outcome,
                    AbortReason = run.AbortReason,
                    AbortKind = run.AbortKind,
                    SkipReason = part.SkipReason,
                    // Totals hold only while the search keeps the version they were worked out under.
                    Totals = part.TotalsSearchVersion == search.Version
                        ? new PartTotals(part.CheapestTotalAmount, part.ChangeAmount, search.Version)
                        : null,
                }
            )
            .AsNoTracking();
    }



    /// <summary>
    /// The lookups each part of a run wants, each counted once for the part.
    /// </summary>
    private async Task<List<PartLookup>> ReadLookupsAsync(List<Guid> partIds, CancellationToken cancellationToken)
    {
        var wanted = await _context
            .SearchItems
            .AsNoTracking()
            .Where(item => partIds.Contains(item.MatrixRunId))
            .Select(item => new { item.MatrixRunId, item.SearchRequestId })
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var requestIds = wanted
            .Select(item => item.SearchRequestId)
            .Distinct()
            .ToList();
        var requests = await _context
            .SearchRequests
            .AsNoTracking()
            .Where(request => requestIds.Contains(request.Id))
            .Select(request => new { request.Id, request.Status, request.CapturedUtc })
            .ToDictionaryAsync(request => request.Id, cancellationToken)
            .ConfigureAwait(false);

        return wanted
            .Select
            (
                item => new PartLookup
                (
                    item.MatrixRunId,
                    requests[item.SearchRequestId].Status,
                    requests[item.SearchRequestId].CapturedUtc
                )
            )
            .ToList();
    }



    private IQueryable<DigestDelivery> SentTo(Guid personId)
    {
        return _context
            .DigestDeliveries
            .AsNoTracking()
            .Where(delivery => delivery.RecipientUserId == personId && delivery.Status == DeliveryStatus.Sent && delivery.SentUtc != null);
    }



    /// <summary>One lookup a part of a run wants, with how far it has come.</summary>
    private sealed record PartLookup(Guid PartId, WorkStatus Status, DateTimeOffset? CapturedUtc);
}
