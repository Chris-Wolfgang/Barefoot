using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Data.Results;

/// <summary>
/// The runs of the stored searches, read from the database for the Results screen
/// (DESIGN §12, Results).
/// </summary>
public sealed class ResultStore : IResultStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read through.</param>
    public ResultStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<ResultRunResponse>?> ReadRunsAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var isSeen = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(visibility.Searches())
            .AnyAsync(search => search.Id == searchId, cancellationToken)
            .ConfigureAwait(false);

        if (!isSeen)
        {
            return null;
        }

        // Serves: the runs one search took part in, through ix_matrix_run_search_matrix_id; each
        // run is found by its key.
        return await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.SearchMatrixId == searchId)
            .Join
            (
                _context.Runs,
                part => part.RunId,
                run => run.Id,
                (part, run) => new ResultRunResponse(part.Id, run.StartedUtc, part.Outcome)
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<SearchRunKey?> FindSearchRunAsync
    (
        Guid searchRunId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var found = await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.Id == searchRunId)
            .Join
            (
                _context.SearchMatrices.Where(visibility.Searches()),
                part => part.SearchMatrixId,
                search => search.Id,
                (part, _) => new { part.RunId, part.SearchMatrixId }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return found.Count == 0
            ? null
            : new SearchRunKey(found[0].RunId, found[0].SearchMatrixId);
    }


    /// <inheritdoc />
    public async Task<IReadOnlyList<StoredFlightOption>?> ReadFlightOptionsAsync
    (
        Guid flightSetId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        if (!await IsFlightSetSeenAsync(flightSetId, visibility, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        // Serves: the round trips of one flight set, through ix_flight_option_flight_set_id; their
        // directions through ux_flight_direction_flight_option_id_is_return, and the flights of each
        // direction, in order, through ux_flight_leg_flight_direction_id_sequence.
        var options = _context
            .FlightOptions
            .AsNoTracking()
            .Where(option => option.FlightSetId == flightSetId);
        var directions = _context
            .FlightDirections
            .AsNoTracking()
            .Where(direction => options.Select(option => option.Id).Contains(direction.FlightOptionId));

        var foundOptions = await options
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var foundDirections = await directions
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var legs = await _context
            .FlightLegs
            .AsNoTracking()
            .Where(leg => directions.Select(direction => direction.Id).Contains(leg.FlightDirectionId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var zones = await ZonesOfAsync(legs, cancellationToken).ConfigureAwait(false);

        var legsOf = legs
            .OrderBy(leg => leg.Sequence)
            .ToLookup(leg => leg.FlightDirectionId, leg => LegOf(leg, zones));
        var directionOf = foundDirections.ToDictionary
        (
            direction => (direction.FlightOptionId, direction.IsReturn),
            direction => new StoredFlightDirection(legsOf[direction.Id].ToList(), direction.IsOvernight)
        );

        return foundOptions
            .Select
            (
                option => new StoredFlightOption
                (
                    option.Id,
                    option.FareAmount,
                    DirectionOf(directionOf, option.Id, isReturn: false),
                    DirectionOf(directionOf, option.Id, isReturn: true)
                )
            )
            .ToList();
    }



    /// <summary>
    /// Whether a search that wanted the flight set is one the caller sees.
    /// </summary>
    private Task<bool> IsFlightSetSeenAsync
    (
        Guid flightSetId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        // Serves: the search items one flight set serves, through ix_search_item_flight_set_flight_set_id;
        // each item, its part of the run and its search are found by their keys.
        return _context
            .SearchItemFlightSets
            .AsNoTracking()
            .Where(link => link.FlightSetId == flightSetId)
            .Join
            (
                _context.SearchItems,
                link => link.SearchItemId,
                item => item.Id,
                (_, item) => item.MatrixRunId
            )
            .Join
            (
                _context.MatrixRuns,
                partId => partId,
                part => part.Id,
                (_, part) => part.SearchMatrixId
            )
            .Join
            (
                _context.SearchMatrices.Where(visibility.Searches()),
                searchId => searchId,
                search => search.Id,
                (_, search) => search.Id
            )
            .AnyAsync(cancellationToken);
    }



    /// <summary>
    /// The time zones of the airports the flights leave from and land at, for those that have one.
    /// </summary>
    private Task<Dictionary<string, string?>> ZonesOfAsync(List<FlightLeg> legs, CancellationToken cancellationToken)
    {
        var codes = legs
            .SelectMany(leg => new[] { leg.DepartureAirportCode, leg.ArrivalAirportCode })
            .Distinct(StringComparer.Ordinal)
            .ToList();

        // Serves: each airport by its code, through ux_airport_code.
        return _context
            .Airports
            .AsNoTracking()
            .Where(airport => codes.Contains(airport.Code) && airport.TimeZoneId != null)
            .ToDictionaryAsync(airport => airport.Code, airport => airport.TimeZoneId, StringComparer.Ordinal, cancellationToken);
    }



    private static StoredFlightDirection DirectionOf
    (
        Dictionary<(Guid OptionId, bool IsReturn), StoredFlightDirection> directionOf,
        Guid optionId,
        bool isReturn
    )
    {
        return directionOf.TryGetValue((optionId, isReturn), out var direction)
            ? direction
            : new StoredFlightDirection([], IsOvernight: false);
    }



    private static StoredFlightLeg LegOf(FlightLeg leg, Dictionary<string, string?> zones)
    {
        return new StoredFlightLeg
        (
            new FoundLeg
            (
                leg.DepartureDate,
                leg.DepartureTime,
                leg.DepartureAirportCode,
                zones.GetValueOrDefault(leg.DepartureAirportCode),
                leg.ArrivalTime,
                leg.ArrivalAirportCode,
                zones.GetValueOrDefault(leg.ArrivalAirportCode),
                leg.IsOvernight
            ),
            leg.Carrier,
            leg.FlightNumber,
            leg.OperatingCarrier,
            leg.CabinName
        );
    }
}
