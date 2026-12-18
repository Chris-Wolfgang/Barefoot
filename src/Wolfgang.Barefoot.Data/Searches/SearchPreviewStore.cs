using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Data.Searches;

/// <summary>
/// <see cref="ISearchPreviewStore"/> over Entity Framework Core. It only reads.
/// </summary>
public sealed class SearchPreviewStore : ISearchPreviewStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public SearchPreviewStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<PreviewResort>> ReadResortsAsync
    (
        IReadOnlyList<Guid> resortIds,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(resortIds);

        // Online as a run reads it (RunStore.ReadActiveSearchesAsync): the open span says Online.
        var online = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => resortIds.Contains(span.ResortId) && span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Online)
            .Select(span => span.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resorts = await _context
            .Resorts
            .AsNoTracking()
            .Where(resort => resortIds.Contains(resort.Id))
            .Select(resort => new { resort.Id, resort.Name, resort.ShortName, resort.GatewayAirportId })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return resorts
            .Select(resort => new PreviewResort(resort.Id, resort.Name, resort.ShortName, resort.GatewayAirportId, online.Contains(resort.Id)))
            .ToList();
    }
}
