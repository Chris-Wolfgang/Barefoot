using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.Data.PriceHistory;

/// <summary>
/// What the price history is built from, read from the database (DESIGN §12, Price history). A
/// lookup is shared by every search of a run that wants the same stay (ADR 0004), so one stay has
/// at most one lookup per run, and the history has one price per run.
/// </summary>
public sealed class PriceHistoryStore : IPriceHistoryStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public PriceHistoryStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<PriceHistorySearch?> ReadSearchAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var search = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(visibility.Searches())
            .Where(found => found.Id == searchId)
            .Select
            (
                found => new
                {
                    found.OwnerId,
                    found.NightCount,
                    found.AdultCount,
                    found.ChildCount,
                    found.InfantCount,
                    found.Cabin,
                }
            )
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (search is null)
        {
            return null;
        }

        // Serves: the resorts of one search, through the foreign key's index on search_matrix_id.
        var resortIds = await _context
            .SearchResorts
            .AsNoTracking()
            .Where(resort => resort.SearchMatrixId == searchId)
            .Select(resort => resort.ResortId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new PriceHistorySearch
        (
            search.OwnerId,
            search.NightCount,
            search.AdultCount,
            search.ChildCount,
            search.InfantCount,
            search.Cabin,
            resortIds
        );
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredRoom>> ReadRoomsAsync
    (
        Guid searchId,
        Guid resortId,
        CancellationToken cancellationToken
    )
    {
        // Serves: the search's parts of runs, their lookups and the rooms each lookup found, each
        // through its foreign key's index.
        return await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.SearchMatrixId == searchId)
            .Join
            (
                _context.SearchItems,
                part => part.Id,
                item => item.MatrixRunId,
                (_, item) => item.SearchRequestId
            )
            .Join
            (
                _context.SearchRequests.Where(request => request.ResortId == resortId),
                requestId => requestId,
                request => request.Id,
                (_, request) => request
            )
            .Join
            (
                _context.RoomResults,
                request => request.Id,
                room => room.SearchRequestId,
                (request, room) => new { request.CheckIn, room.RoomCategoryId }
            )
            .Join
            (
                _context.RoomCategories,
                found => found.RoomCategoryId,
                category => category.Id,
                (found, category) => new StoredRoom(category.Id, category.Name, found.CheckIn)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredPrice>> ReadPricesAsync(PriceLookup lookup, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lookup);

        var found = await Requests(lookup)
            .Join
            (
                _context.Runs,
                request => request.RunId,
                run => run.Id,
                (request, run) => new { request.Id, request.CapturedUtc, run.StartedUtc }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ids = found
            .Select(request => request.Id)
            .ToList();

        var roomAmounts = await RoomAmountsAsync(ids, lookup.RoomCategoryId, cancellationToken).ConfigureAwait(false);
        var fareAmounts = lookup.DepartureAirportId is { } airportId
            ? await FareAmountsAsync(ids, airportId, lookup, cancellationToken).ConfigureAwait(false)
            : [];

        return found
            .Select(request => new { request.Id, CapturedUtc = request.CapturedUtc ?? request.StartedUtc })
            .Where(request => lookup.FromUtc is not { } from || request.CapturedUtc >= from)
            .OrderBy(request => request.CapturedUtc)
            .ThenBy(request => request.Id)
            .Select
            (
                request => new StoredPrice
                (
                    request.CapturedUtc,
                    roomAmounts.GetValueOrDefault(request.Id),
                    fareAmounts.TryGetValue(request.Id, out var fare) ? fare : null
                )
            )
            .ToList();
    }



    /// <summary>
    /// The finished lookups of the stay, and when an owner is given, only those one of the owner's
    /// searches asked for.
    /// </summary>
    private IQueryable<SearchRequest> Requests(PriceLookup lookup)
    {
        // Serves: the lookups of one resort across runs, through ix_search_request_resort_id.
        var requests = _context
            .SearchRequests
            .AsNoTracking()
            .Where
            (
                request => request.ResortId == lookup.ResortId
                    && request.CheckIn == lookup.CheckIn
                    && request.CheckOut == lookup.CheckOut
                    && request.AdultCount == lookup.AdultCount
                    && request.ChildCount == lookup.ChildCount
                    && request.InfantCount == lookup.InfantCount
                    && request.Status != WorkStatus.Pending
            );

        if (lookup.OwnerId is { } ownerId)
        {
            requests = requests.Where
            (
                request => _context
                    .SearchItems
                    .Where(item => item.SearchRequestId == request.Id)
                    .Join(_context.MatrixRuns, item => item.MatrixRunId, part => part.Id, (_, part) => part.SearchMatrixId)
                    .Join(_context.SearchMatrices, searchId => searchId, search => search.Id, (_, search) => search.OwnerId)
                    .Any(owner => owner == ownerId)
            );
        }

        return requests;
    }



    /// <summary>
    /// The cheapest price of one room in each lookup that offered it and did not sell it out.
    /// </summary>
    private async Task<Dictionary<Guid, decimal?>> RoomAmountsAsync
    (
        List<Guid> requestIds,
        Guid roomCategoryId,
        CancellationToken cancellationToken
    )
    {
        // Serves: the rooms of the lookups, through ix_room_result_search_request_id. The minimum
        // is taken here: SQLite cannot aggregate decimals.
        var rooms = await _context
            .RoomResults
            .AsNoTracking()
            .Where
            (
                room => requestIds.Contains(room.SearchRequestId)
                    && room.RoomCategoryId == roomCategoryId
                    && !room.IsSoldOut
                    && room.TotalAmount != null
            )
            .Select(room => new { room.SearchRequestId, room.TotalAmount })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rooms
            .GroupBy(room => room.SearchRequestId)
            .ToDictionary(group => group.Key, group => group.Min(room => room.TotalAmount));
    }



    /// <summary>
    /// The cheapest airfare of each lookup from one airport: over the flight sets the lookup's
    /// searches asked for, that succeeded and are in the cabin asked for.
    /// </summary>
    private async Task<Dictionary<Guid, decimal>> FareAmountsAsync
    (
        List<Guid> requestIds,
        Guid airportId,
        PriceLookup lookup,
        CancellationToken cancellationToken
    )
    {
        var flightSets = _context
            .FlightSets
            .Where(flights => flights.OriginAirportId == airportId && flights.Status == WorkStatus.Succeeded);

        if (lookup.Cabin is { } cabin)
        {
            flightSets = flightSets.Where(flights => flights.Cabin == cabin);
        }

        // Serves: the items of the lookups (ix_search_item_search_request_id), their flight sets
        // (ix_search_item_flight_set_search_item_id_flight_set_id) and the fares of each.
        var fares = await _context
            .SearchItems
            .AsNoTracking()
            .Where(item => requestIds.Contains(item.SearchRequestId))
            .Join
            (
                _context.SearchItemFlightSets,
                item => item.Id,
                link => link.SearchItemId,
                (item, link) => new { item.SearchRequestId, link.FlightSetId }
            )
            .Join
            (
                flightSets,
                wanted => wanted.FlightSetId,
                flights => flights.Id,
                (wanted, flights) => new { wanted.SearchRequestId, FlightSetId = flights.Id }
            )
            .Join
            (
                _context.FlightOptions,
                wanted => wanted.FlightSetId,
                option => option.FlightSetId,
                (wanted, option) => new { wanted.SearchRequestId, option.FareAmount }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return fares
            .GroupBy(fare => fare.SearchRequestId)
            .ToDictionary(group => group.Key, group => group.Min(fare => fare.FareAmount));
    }
}
