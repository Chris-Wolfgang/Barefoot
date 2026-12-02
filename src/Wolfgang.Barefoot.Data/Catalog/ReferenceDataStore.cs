using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Paging;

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
        var fetched = await Keyset
            .FromCursor(matching, query, airport => airport.Code)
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
                .Select(airport => AirportOf(airport, counts))
                .ToList(),
            total,
            airport => (airport.Code, airport.Id)
        );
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



    private static AirportResponse AirportOf(Airport airport, Dictionary<Guid, int>? counts)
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



    /// <inheritdoc />
    public async Task<DateTimeOffset?> ReadLastRefreshAsync(CancellationToken cancellationToken)
    {
        var received = await _context
            .CatalogRefreshes
            .AsNoTracking()
            .Where(refresh => refresh.RefusalReason == null)
            .Select(refresh => refresh.ReceivedUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // SQLite cannot take the largest of a DateTimeOffset column, so it is taken here; there
        // are two rows per refresh.
        return received.Count == 0
            ? null
            : received.Max();
    }



    /// <inheritdoc />
    public async Task<Page<ResortResponse>> ListResortsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);

        var matching = _context
            .Resorts
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(find))
        {
            var text = find.Trim();

            matching = matching.Where
            (
                resort => resort.Code.Contains(text)
                    || resort.Name.Contains(text)
                    || (resort.ShortName != null && resort.ShortName.Contains(text))
                    || resort.Island.Contains(text)
            );
        }

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of resorts in code order. Uses the unique index on resort.code; a code
        // is one resort, so the keyset needs no second column.
        var fetched = await Keyset
            .FromCursor(matching, query, resort => resort.Code)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var facts = await ReadResortFactsAsync(fetched, withSearchCounts, cancellationToken).ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            fetched
                .Select(resort => ResortOf(resort, facts))
                .ToList(),
            total,
            resort => (resort.Code, resort.Id)
        );
    }



    /// <summary>
    /// What a page of resorts shows that is not on the resort's own row: the code of each gateway
    /// airport, since when a resort is offline, and how many searches include it.
    /// </summary>
    private async Task<ResortFacts> ReadResortFactsAsync
    (
        List<Resort> resorts,
        bool withSearchCounts,
        CancellationToken cancellationToken
    )
    {
        var ids = resorts
            .Select(resort => resort.Id)
            .ToList();
        var gatewayIds = resorts
            .Select(resort => resort.GatewayAirportId)
            .OfType<Guid>()
            .Distinct()
            .ToList();

        var gatewayCodes = await _context
            .Airports
            .AsNoTracking()
            .Where(airport => gatewayIds.Contains(airport.Id))
            .ToDictionaryAsync(airport => airport.Id, airport => airport.Code, cancellationToken)
            .ConfigureAwait(false);

        var offlineSince = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => ids.Contains(span.ResortId) && span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Offline)
            .ToDictionaryAsync(span => span.ResortId, span => span.EffDate, cancellationToken)
            .ConfigureAwait(false);

        var searchCounts = withSearchCounts
            ? await _context
                .SearchResorts
                .AsNoTracking()
                .Where(link => ids.Contains(link.ResortId))
                .GroupBy(link => link.ResortId)
                .Select(uses => new { ResortId = uses.Key, Count = uses.Count() })
                .ToDictionaryAsync(uses => uses.ResortId, uses => uses.Count, cancellationToken)
                .ConfigureAwait(false)
            : null;

        return new ResortFacts(gatewayCodes, offlineSince, searchCounts);
    }



    private static ResortResponse ResortOf(Resort resort, ResortFacts facts)
    {
        return new ResortResponse
        (
            resort.Id,
            resort.Code,
            resort.Name,
            resort.ShortName,
            resort.Brand,
            resort.Island,
            resort.GatewayAirportId is { } gatewayId ? facts.GatewayCodes.GetValueOrDefault(gatewayId) : null,
            resort.DriveMinutes,
            facts.OfflineSince.TryGetValue(resort.Id, out var since) ? since : null,
            resort.FirstSeenUtc,
            facts.SearchCounts?.GetValueOrDefault(resort.Id),
            resort.Version
        );
    }



    /// <summary>
    /// What a page of resorts shows that is not on the resort's own row.
    /// </summary>
    private sealed record ResortFacts
    (
        Dictionary<Guid, string> GatewayCodes,
        Dictionary<Guid, DateOnly> OfflineSince,
        Dictionary<Guid, int>? SearchCounts
    );
}
