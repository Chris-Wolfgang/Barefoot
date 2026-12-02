using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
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
