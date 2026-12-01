using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Data.Catalog;

/// <summary>
/// The reference data as the pickers and the Admin's Reference data page read it, from the
/// database, one page at a time by keyset (ADR 0012 §5).
/// </summary>
public sealed class ReferenceDataStore : IReferenceDataStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public ReferenceDataStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<Page<AirportResponse>> ListAirportsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var matching = _context
            .Airports
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(find))
        {
            var text = find.Trim();

            matching = matching.Where(airport => airport.Code.Contains(text) || airport.Name.Contains(text));
        }

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of airports in code order. Uses the unique index on airport.code; a code
        // is one airport, so the keyset needs no second column.
        var fetched = await FromCursor(matching, query)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var counts = withSearchCounts
            ? await ReadSearchCountsAsync(fetched, cancellationToken).ConfigureAwait(false)
            : null;

        return PageSlice.Of
        (
            query,
            fetched
                .Select(airport => ResponseOf(airport, counts))
                .ToList(),
            total,
            airport => (airport.Code, airport.Id)
        );
    }



    /// <summary>
    /// The airports from the cursor onwards, in the direction to fetch: the order of the list, or
    /// its reverse for a page that lies before the cursor.
    /// </summary>
    private static IQueryable<Airport> FromCursor(IQueryable<Airport> airports, PageQuery query)
    {
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);

        if (cursor is not null)
        {
            var code = cursor.SortValue;

            airports = ascending
                ? airports.Where(airport => string.Compare(airport.Code, code) > 0)
                : airports.Where(airport => string.Compare(airport.Code, code) < 0);
        }

        return ascending
            ? airports.OrderBy(airport => airport.Code)
            : airports.OrderByDescending(airport => airport.Code);
    }



    /// <summary>
    /// How many searches depart from each of the airports; an airport no search uses is not in
    /// the answer.
    /// </summary>
    private Task<Dictionary<Guid, int>> ReadSearchCountsAsync(List<Airport> airports, CancellationToken cancellationToken)
    {
        var ids = airports
            .Select(airport => airport.Id)
            .ToList();

        return _context
            .SearchDepartureAirports
            .AsNoTracking()
            .Where(link => ids.Contains(link.AirportId))
            .GroupBy(link => link.AirportId)
            .Select(uses => new { AirportId = uses.Key, Count = uses.Count() })
            .ToDictionaryAsync(uses => uses.AirportId, uses => uses.Count, cancellationToken);
    }



    private static AirportResponse ResponseOf(Airport airport, Dictionary<Guid, int>? counts)
    {
        return new AirportResponse
        (
            airport.Id,
            airport.Code,
            airport.Name,
            airport.TimeZoneId,
            airport.IsDeparture,
            airport.IsGateway,
            airport.FirstSeenUtc,
            counts?.GetValueOrDefault(airport.Id),
            airport.Version
        );
    }
}
