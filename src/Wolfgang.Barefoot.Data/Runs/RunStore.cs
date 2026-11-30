using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Data.Runs;

/// <summary>
/// The runs in the database, and the searches a run is made from (DESIGN §5 and §8).
/// </summary>
public sealed class RunStore : IRunStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public RunStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">An active search has no usable check-in window.</exception>
    public async Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken)
    {
        var searches = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(search => search.Status == SearchStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resorts = await _context
            .SearchResorts
            .AsNoTracking()
            .Join
            (
                _context.Resorts,
                link => link.ResortId,
                resort => resort.Id,
                (link, resort) => new SearchResortRow(link.SearchMatrixId, resort.Id, resort.Code, resort.GatewayAirportId)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var online = await _context
            .ResortSpans
            .AsNoTracking()
            .Where(span => span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Online)
            .Select(span => span.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var airports = await _context
            .SearchDepartureAirports
            .AsNoTracking()
            .Join
            (
                _context.Airports,
                link => link.AirportId,
                airport => airport.Id,
                (link, airport) => new SearchAirportRow(link.SearchMatrixId, airport.Id, airport.Code)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var resortsBySearch = resorts.ToLookup(row => row.SearchId);
        var airportsBySearch = airports.ToLookup(row => row.SearchId);
        var onlineIds = online.ToHashSet();

        return searches
            .OrderBy(search => search.CreatedUtc)
            .ThenBy(search => search.Id)
            .Select(search => ActiveSearchOf(search, resortsBySearch[search.Id], airportsBySearch[search.Id], onlineIds))
            .ToList();
    }



    /// <inheritdoc />
    public async Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken)
    {
        var last = await _context
            .Runs
            .AsNoTracking()
            .OrderByDescending(run => run.StartedUtc)
            .ThenByDescending(run => run.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (last is null)
        {
            return null;
        }

        var roomLease = await _context
            .SearchRequests
            .Where(request => request.RunId == last.Id)
            .MaxAsync(request => request.LeaseExpiresUtc, cancellationToken)
            .ConfigureAwait(false);

        var flightLease = await _context
            .FlightSets
            .Where(flights => flights.RunId == last.Id)
            .MaxAsync(flights => flights.LeaseExpiresUtc, cancellationToken)
            .ConfigureAwait(false);

        return new RunState(last.Id, last.Status, Later(roomLease, flightLease));
    }



    private static DateTimeOffset? Later(DateTimeOffset? left, DateTimeOffset? right)
    {
        if (left is null)
        {
            return right;
        }

        return right > left ? right : left;
    }



    private static ActiveSearch ActiveSearchOf
    (
        SearchMatrix search,
        IEnumerable<SearchResortRow> resorts,
        IEnumerable<SearchAirportRow> airports,
        HashSet<Guid> online
    )
    {
        return new ActiveSearch
        {
            SearchId = search.Id,
            Resorts = resorts
                .OrderBy(row => row.Code, StringComparer.Ordinal)
                .Select(row => new ActiveSearchResort(row.ResortId, row.GatewayAirportId, online.Contains(row.ResortId)))
                .ToList(),
            Window = WindowOf(search),
            NightCount = search.NightCount,
            AdultCount = search.AdultCount,
            ChildCount = search.ChildCount,
            InfantCount = search.InfantCount,
            RunOrder = search.RunOrder,
            Cabin = search.IncludeFlights ? search.Cabin : null,
            DepartureAirportIds = search.IncludeFlights
                ? airports
                    .OrderBy(row => row.Code, StringComparer.Ordinal)
                    .Select(row => row.AirportId)
                    .ToList()
                : [],
        };
    }



    private static CheckInWindow WindowOf(SearchMatrix search)
    {
        return search switch
        {
            {
                WindowKind: WindowKind.Recurring,
                RecurringFirstMonth: { } firstMonth,
                RecurringFirstDay: { } firstDay,
                RecurringLastMonth: { } lastMonth,
                RecurringLastDay: { } lastDay,
            } => new RecurringWindow(new MonthDay(firstMonth, firstDay), new MonthDay(lastMonth, lastDay)),
            {
                WindowKind: WindowKind.OneTime,
                FirstCheckIn: { } first,
                LastCheckIn: { } last,
            } => new OneTimeWindow(first, last),
            _ => throw new InvalidOperationException($"The active search {search.Id} has no usable check-in window."),
        };
    }



    private sealed record SearchResortRow
    (
        Guid SearchId,
        Guid ResortId,
        string Code,
        Guid? GatewayAirportId
    );



    private sealed record SearchAirportRow(Guid SearchId, Guid AirportId, string Code);
}
