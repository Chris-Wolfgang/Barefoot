using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Digests;

/// <summary>
/// What a run found for a search, read from the database (DESIGN §8 and §9).
/// </summary>
public sealed class DigestSource : IDigestSource
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a source over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public DigestSource(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<FoundRoom>> ReadRoomsAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var rows = await ReadRowsAsync(runId, searchId, cancellationToken).ConfigureAwait(false);

        var resultIds = rows
            .Select(row => row.Result.Id)
            .ToList();
        var features = await _context
            .RoomResultFeatures
            .AsNoTracking()
            .Where(feature => resultIds.Contains(feature.RoomResultId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var valueIds = rows
            .SelectMany(row => new[] { row.Result.RoomLevelId, row.Result.RoomViewId, row.Result.RoomTypeId })
            .OfType<Guid>()
            .Concat(features.Select(feature => feature.VocabularyValueId))
            .Distinct()
            .ToList();
        var names = await _context
            .VocabularyValues
            .AsNoTracking()
            .Where(value => valueIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, value => value.Value, cancellationToken)
            .ConfigureAwait(false);

        var featuresOf = features.ToLookup(feature => feature.RoomResultId, feature => feature.VocabularyValueId);

        return rows
            .Select(row => RoomOf(row, featuresOf[row.Result.Id], names))
            .OrderBy(room => room.CheckIn)
            .ThenBy(room => room.RoomName, StringComparer.Ordinal)
            .ThenBy(room => room.ResortId)
            .ToList();
    }



    private Task<List<RoomRow>> ReadRowsAsync(Guid runId, Guid searchId, CancellationToken cancellationToken)
    {
        var wanted = _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.RunId == runId && part.SearchMatrixId == searchId)
            .Join
            (
                _context.SearchItems,
                part => part.Id,
                item => item.MatrixRunId,
                (_, item) => item
            );

        return wanted
            .Join
            (
                _context.SearchRequests,
                item => item.SearchRequestId,
                request => request.Id,
                (item, request) => new { ItemId = item.Id, Request = request }
            )
            .Join
            (
                _context.RoomResults,
                stay => stay.Request.Id,
                result => result.SearchRequestId,
                (stay, result) => new { stay.ItemId, stay.Request, Result = result }
            )
            .Join
            (
                _context.RoomCategories,
                found => found.Result.RoomCategoryId,
                category => category.Id,
                (found, category) => new RoomRow
                (
                    found.ItemId,
                    found.Request.ResortId,
                    found.Request.CheckIn,
                    found.Request.CheckOut,
                    category.Name,
                    found.Result
                )
            )
            .ToListAsync(cancellationToken);
    }



    private static FoundRoom RoomOf(RoomRow row, IEnumerable<Guid> featureIds, Dictionary<Guid, string> names)
    {
        return new FoundRoom
        {
            SearchItemId = row.SearchItemId,
            ResortId = row.ResortId,
            CheckIn = row.CheckIn,
            CheckOut = row.CheckOut,
            RoomCategoryId = row.Result.RoomCategoryId,
            RoomName = row.RoomName,
            Level = ValueOf(row.Result.RoomLevelId, names),
            View = ValueOf(row.Result.RoomViewId, names),
            Type = ValueOf(row.Result.RoomTypeId, names),
            Features = featureIds
                .Select(id => new NamedValue(id, names[id]))
                .OrderBy(feature => feature.Name, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            IsSoldOut = row.Result.IsSoldOut,
            TotalAmount = row.Result.TotalAmount,
            RegularAmount = row.Result.RegularAmount,
            Promotion = row.Result.Promotion,
        };
    }



    private static NamedValue? ValueOf(Guid? id, Dictionary<Guid, string> names)
    {
        return id is { } known
            ? new NamedValue(known, names[known])
            : null;
    }



    /// <summary>
    /// One room result with the stay it was found for and its category's name.
    /// </summary>
    private sealed record RoomRow
    (
        Guid SearchItemId,
        Guid ResortId,
        DateOnly CheckIn,
        DateOnly CheckOut,
        string RoomName,
        RoomResult Result
    );
}
