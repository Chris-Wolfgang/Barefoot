using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Catalog;

/// <summary>
/// The catalog of airports and resorts in the database (DESIGN §5 and §7). An airport is active when
/// one can fly from it; a resort is active when its open span says it is online. Each write is one
/// <c>SaveChanges</c>, so the changes of a snapshot and the row that records it are stored together
/// or not at all (ADR 0017 §5).
/// </summary>
public sealed class CatalogStore : ICatalogStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read and write through.</param>
    public CatalogStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogEntry<AirportSnapshotEntry>>> ReadAirportsAsync(CancellationToken cancellationToken)
    {
        var airports = await _context
            .Airports
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return airports
            .OrderBy(airport => airport.Code, StringComparer.Ordinal)
            .Select(airport => new CatalogEntry<AirportSnapshotEntry>(FactsOf(airport), airport.IsDeparture))
            .ToList();
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogEntry<ResortSnapshotEntry>>> ReadResortsAsync(CancellationToken cancellationToken)
    {
        var airportCodes = await _context
            .Airports
            .AsNoTracking()
            .ToDictionaryAsync(airport => airport.Id, airport => airport.Code, cancellationToken)
            .ConfigureAwait(false);

        var online = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Online)
            .Select(span => span.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resorts = await _context
            .Resorts
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return resorts
            .OrderBy(resort => resort.Code, StringComparer.Ordinal)
            .Select(resort => new CatalogEntry<ResortSnapshotEntry>(FactsOf(resort, airportCodes), online.Contains(resort.Id)))
            .ToList();
    }



    /// <inheritdoc />
    public async Task ApplyAsync(CatalogChanges<AirportSnapshotEntry> changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        var airports = await _context
            .Airports
            .ToDictionaryAsync(airport => airport.Code, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        Change(changes, airports);
        Record(CatalogKind.Airports, changes);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    /// <exception cref="DbUpdateConcurrencyException">
    /// Another snapshot ended or changed an open span this one read, between this read and this save
    /// (Barefoot#901). Nothing was stored; the next refresh reads the catalog afresh.
    /// </exception>
    public async Task ApplyAsync(CatalogChanges<ResortSnapshotEntry> changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);

        if (changes.RefusalReason is null)
        {
            var airports = await _context
                .Airports
                .ToDictionaryAsync(airport => airport.Code, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

            var resorts = await _context
                .Resorts
                .ToDictionaryAsync(resort => resort.Code, StringComparer.Ordinal, cancellationToken)
                .ConfigureAwait(false);

            var open = await _context
                .ResortSpans
                .Where(span => span.EndDate == ResortSpan.OpenEnd)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            Change(changes, resorts, airports, LatestPerResort(open));
        }

        Record(CatalogKind.Resorts, changes);

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    private void Change(CatalogChanges<AirportSnapshotEntry> changes, Dictionary<string, Airport> airports)
    {
        foreach (var entry in changes.Added)
        {
            var airport = new Airport
            {
                Id = Guid.NewGuid(),
                Code = entry.Code,
                Name = entry.Name,
                City = entry.City,
                Country = entry.Country,
                FirstSeenUtc = changes.ReceivedUtc,
            };

            Write(airport, entry);
            _context.Airports.Add(airport);
        }

        foreach (var entry in changes.Updated)
        {
            Write(airports[entry.Code], entry);
        }

        foreach (var code in changes.Deactivated)
        {
            airports[code].IsDeparture = false;
        }
    }



    private void Change
    (
        CatalogChanges<ResortSnapshotEntry> changes,
        Dictionary<string, Resort> resorts,
        Dictionary<string, Airport> airports,
        Dictionary<Guid, ResortSpan> openSpans
    )
    {
        var today = DateOnly.FromDateTime(changes.ReceivedUtc.UtcDateTime);

        foreach (var entry in changes.Added)
        {
            var resort = new Resort
            {
                Id = Guid.NewGuid(),
                Code = entry.Code,
                Name = entry.Name,
                Brand = entry.Brand,
                Island = entry.Island,
                FirstSeenUtc = changes.ReceivedUtc,
            };

            Write(resort, entry, airports);
            resorts.Add(resort.Code, resort);
            _context.Resorts.Add(resort);
            _context.ResortSpans.Add(SpanOf(resort.Id, ResortSpan.OpenStart, ResortSpanStatus.Online));
        }

        foreach (var entry in changes.Updated)
        {
            var resort = resorts[entry.Code];

            Write(resort, entry, airports);
            SetStatus(openSpans, resort.Id, ResortSpanStatus.Online, today);
        }

        foreach (var code in changes.Deactivated)
        {
            SetStatus(openSpans, resorts[code].Id, ResortSpanStatus.Offline, today);
        }

        var gateways = resorts
            .Values
            .Select(resort => resort.GatewayAirportId)
            .ToHashSet();

        foreach (var airport in airports.Values)
        {
            airport.IsGateway = gateways.Contains(airport.Id);
        }
    }



    private void Record<T>(CatalogKind kind, CatalogChanges<T> changes)
        where T : notnull
    {
        _context.CatalogRefreshes.Add(RowOf(kind, changes));
    }



    /// <summary>
    /// Gives a resort the status from <paramref name="today"/> on. A span that began today takes the
    /// new status as it is: there is no earlier day to keep the old status for.
    /// </summary>
    private void SetStatus
    (
        Dictionary<Guid, ResortSpan> openSpans,
        Guid resortId,
        ResortSpanStatus status,
        DateOnly today
    )
    {
        if (!openSpans.TryGetValue(resortId, out var open))
        {
            _context.ResortSpans.Add(SpanOf(resortId, ResortSpan.OpenStart, status));

            return;
        }

        if (open.Status == status)
        {
            return;
        }

        if (open.EffDate >= today)
        {
            open.Status = status;

            return;
        }

        open.EndDate = today.AddDays(-1);
        _context.ResortSpans.Add(SpanOf(resortId, today, status));
    }



    /// <summary>
    /// The open span of each resort. A resort has one; should a row written before Barefoot#901 give it
    /// two, the one that began last is taken, so one bad row does not stop every refresh.
    /// </summary>
    internal static Dictionary<Guid, ResortSpan> LatestPerResort(IEnumerable<ResortSpan> openSpans)
    {
        return openSpans
            .GroupBy(span => span.ResortId)
            .ToDictionary
            (
                spans => spans.Key,
                spans => spans
                    .OrderByDescending(span => span.EffDate)
                    .First()
            );
    }



    private static ResortSpan SpanOf(Guid resortId, DateOnly effDate, ResortSpanStatus status)
    {
        return new ResortSpan
        {
            Id = Guid.NewGuid(),
            ResortId = resortId,
            EffDate = effDate,
            Status = status,
        };
    }



    private static void Write(Airport airport, AirportSnapshotEntry entry)
    {
        airport.Name = entry.Name;
        airport.City = entry.City;
        airport.State = entry.State;
        airport.Country = entry.Country;
        airport.IsDeparture = true;
    }



    private static void Write(Resort resort, ResortSnapshotEntry entry, Dictionary<string, Airport> airports)
    {
        resort.Name = entry.Name;
        resort.Brand = entry.Brand;
        resort.Island = entry.Island;

        // A gateway the catalog does not hold is stored as none: the airports are refreshed first
        // (ICatalogService), and the next snapshot of resorts sets it once the airport is there.
        resort.GatewayAirportId = entry.GatewayAirportCode is not null && airports.TryGetValue(entry.GatewayAirportCode, out var gateway)
            ? gateway.Id
            : null;
    }



    private static AirportSnapshotEntry FactsOf(Airport airport)
    {
        return new AirportSnapshotEntry
        (
            airport.Code,
            airport.Name,
            airport.City,
            airport.State,
            airport.Country
        );
    }



    private static ResortSnapshotEntry FactsOf(Resort resort, Dictionary<Guid, string> airportCodes)
    {
        return new ResortSnapshotEntry
        (
            resort.Code,
            resort.Name,
            resort.Brand,
            resort.Island,
            resort.GatewayAirportId is { } gatewayId ? airportCodes[gatewayId] : null
        );
    }



    private static CatalogRefresh RowOf<T>(CatalogKind kind, CatalogChanges<T> changes)
        where T : notnull
    {
        return new CatalogRefresh
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            ReceivedUtc = changes.ReceivedUtc,
            AddedCount = changes.Added.Count,
            UpdatedCount = changes.Updated.Count,
            DeactivatedCount = changes.Deactivated.Count,
            WarningCount = changes.WarningCount,
            RefusalReason = changes.RefusalReason,
        };
    }
}
