using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// The names a run tells owners about, and the searches it takes out of the runs, in the database
/// (DESIGN §4 and §8).
/// </summary>
public sealed class RunNoticeStore : IRunNoticeStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read and write through.</param>
    public RunNoticeStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<RunNoticeFacts> ReadFactsAsync
    (
        IReadOnlyCollection<Guid> searchIds,
        IReadOnlyCollection<Guid> resortIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(searchIds);
        ArgumentNullException.ThrowIfNull(resortIds);

        var searches = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(search => searchIds.Contains(search.Id))
            .ToDictionaryAsync(search => search.Id, search => new SearchOwner(search.OwnerId, search.Name), cancellationToken)
            .ConfigureAwait(false);
        var resorts = await _context
            .Resorts
            .AsNoTracking()
            .Where(resort => resortIds.Contains(resort.Id))
            .ToDictionaryAsync(resort => resort.Id, resort => resort.Name, cancellationToken)
            .ConfigureAwait(false);

        return new RunNoticeFacts(searches, resorts);
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ReadResortsBackOnlineAsync(CancellationToken cancellationToken)
    {
        // Serves: the resorts whose "offline" issue can be put right. The open issues of the kind
        // are few; the span read uses the index on resort_span.resort_id.
        var named = await _context
            .OpenIssues
            .AsNoTracking()
            .Where(issue => issue.Kind == IssueKind.ResortOffline && issue.ResolvedUtc == null && issue.TargetId != null)
            .Select(issue => issue.TargetId!.Value)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (named.Count == 0)
        {
            return [];
        }

        return await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => named.Contains(span.ResortId) && span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Online)
            .Select(span => span.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<int> DeactivateAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(searchIds);

        var active = await _context
            .SearchMatrices
            .Where(search => searchIds.Contains(search.Id) && search.Status == SearchStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var search in active)
        {
            search.Status = SearchStatus.Inactive;
        }

        await _context
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return active.Count;
    }
}
