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
            // The text is looked for in the code, the name and the city, so that an airport can be
            // picked by its city. Case is ignored on every column. The codes have a binary collation
            // and the names the database's own, so both sides are made upper case: the same on any
            // database.
            var text = find
                .Trim()
                .ToUpperInvariant();

            matching = matching.Where
            (
                airport => airport.Code.ToUpper().Contains(text)
                    || airport.Name.ToUpper().Contains(text)
                    || airport.City.ToUpper().Contains(text)
            );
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
            airport.City,
            airport.TimeZoneId,
            airport.IsDeparture,
            airport.IsGateway,
            airport.FirstSeenUtc,
            counts?.GetValueOrDefault(airport.Id),
            airport.Version
        );
    }



    /// <inheritdoc />
    public Task<DateTimeOffset?> ReadLastRefreshAsync(CancellationToken cancellationToken)
    {
        // Serves: when the catalog was last refreshed. An instant is stored so that the database
        // can compare it (DATABASE-CONVENTIONS), so the largest is taken there; no row gives null.
        return _context
            .CatalogRefreshes
            .AsNoTracking()
            .Where(refresh => refresh.RefusalReason == null)
            .Select(refresh => (DateTimeOffset?)refresh.ReceivedUtc)
            .MaxAsync(cancellationToken);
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
            // Case is ignored on every column, as for the airports.
            var text = find
                .Trim()
                .ToUpperInvariant();

            matching = matching.Where
            (
                resort => resort.Code.ToUpper().Contains(text)
                    || resort.Name.ToUpper().Contains(text)
                    || (resort.ShortName != null && resort.ShortName.ToUpper().Contains(text))
                    || resort.Island.ToUpper().Contains(text)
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



    /// <inheritdoc />
    public async Task<ReferenceWrite<AirportResponse>> ChangeAirportZoneAsync
    (
        Guid id,
        long version,
        string timeZoneId,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(timeZoneId);

        // Serves: one airport by its key.
        var stored = await _context
            .Airports
            .SingleOrDefaultAsync(airport => airport.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.NotFound);
        }

        if (stored.Version != version)
        {
            return new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Stale);
        }

        stored.TimeZoneId = timeZoneId;

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed the airport between this read and this save. Nothing reads this
            // context after the answer, so what it still tracks does not matter.
            return new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Stale);
        }

        var counts = await ReadSearchCountsAsync([stored], cancellationToken).ConfigureAwait(false);

        return new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Done, AirportOf(stored, counts));
    }



    /// <inheritdoc />
    public async Task<ReferenceWrite<ResortResponse>> ChangeResortAsync
    (
        Guid id,
        long version,
        ResortEdit edit,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(edit);

        // Serves: one resort by its key.
        var stored = await _context
            .Resorts
            .SingleOrDefaultAsync(resort => resort.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (stored is null)
        {
            return new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.NotFound);
        }

        if (stored.Version != version)
        {
            return new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.Stale);
        }

        stored.ShortName = edit.ShortName;
        stored.DriveMinutes = edit.DriveMinutes;

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed the resort between this read and this save. Nothing reads this
            // context after the answer, so what it still tracks does not matter.
            return new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.Stale);
        }

        var facts = await ReadResortFactsAsync([stored], withSearchCounts: true, cancellationToken).ConfigureAwait(false);

        return new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.Done, ResortOf(stored, facts));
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

        var openSpans = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => ids.Contains(span.ResortId) && span.EndDate == ResortSpan.OpenEnd)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var offlineSince = CatalogStore
            .LatestPerResort(openSpans)
            .Values
            .Where(span => span.Status == ResortSpanStatus.Offline)
            .ToDictionary(span => span.ResortId, span => span.EffDate);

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
