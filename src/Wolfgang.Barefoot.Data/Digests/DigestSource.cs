using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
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



    /// <inheritdoc />
    public async Task<IReadOnlyList<FoundFare>> ReadFaresAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var wanted = WantedFlightSets(runId, searchId);
        var setIds = wanted.Select(want => want.FlightSetId);
        var options = _context
            .FlightOptions
            .AsNoTracking()
            .Where(option => setIds.Contains(option.FlightSetId));
        var directions = _context
            .FlightDirections
            .AsNoTracking()
            .Where(direction => options.Select(option => option.Id).Contains(direction.FlightOptionId));

        var wants = await wanted
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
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
        var zones = await _context
            .Airports
            .AsNoTracking()
            .Where(airport => airport.TimeZoneId != null)
            .ToDictionaryAsync(airport => airport.Code, airport => airport.TimeZoneId, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);

        var legsOf = legs
            .OrderBy(leg => leg.Sequence)
            .ToLookup(leg => leg.FlightDirectionId, leg => LegOf(leg, zones));
        var flightsOf = foundDirections.ToLookup
        (
            direction => (direction.FlightOptionId, direction.IsReturn),
            direction => legsOf[direction.Id]
        );
        var optionsOf = foundOptions.ToLookup(option => option.FlightSetId);

        return wants
            .SelectMany(want => optionsOf[want.FlightSetId].Select(option => FareOf(want, option, flightsOf)))
            .OrderBy(fare => fare.OriginAirportCode, StringComparer.Ordinal)
            .ThenBy(fare => fare.FareAmount)
            .ThenBy(fare => fare.SearchItemId)
            .ToList();
    }



    /// <inheritdoc />
    public Task<DigestSearch?> ReadSearchAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        return new DigestSearchReader(_context).ReadAsync(runId, searchId, cancellationToken);
    }



    /// <inheritdoc />
    public async Task<Guid?> ReadPreviousRunAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var starts = await _context
            .Runs
            .AsNoTracking()
            .Where(run => run.Id == runId)
            .Select(run => run.StartedUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (starts.Count == 0)
        {
            return null;
        }

        var started = starts[0];

        // Serves: the latest earlier run that made a digest for the search. One row is read; the
        // database compares and orders the start instants.
        return await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.SearchMatrixId == searchId && part.Stage >= SearchRunStage.Aggregated)
            .Join
            (
                _context.Runs,
                part => part.RunId,
                run => run.Id,
                (_, run) => new { run.Id, run.StartedUtc }
            )
            .Where(run => run.StartedUtc < started)
            .OrderByDescending(run => run.StartedUtc)
            .Select(run => (Guid?)run.Id)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<DigestProgress> ReadProgressAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var items = _context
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

        var rooms = await _context
            .SearchRequests
            .AsNoTracking()
            .Where(request => items.Select(item => item.SearchRequestId).Contains(request.Id))
            .Select(request => request.Status)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var flightSetIds = items.Join
        (
            _context.SearchItemFlightSets,
            item => item.Id,
            link => link.SearchItemId,
            (_, link) => link.FlightSetId
        );

        var flights = await _context
            .FlightSets
            .AsNoTracking()
            .Where(flightSet => flightSetIds.Contains(flightSet.Id))
            .Select(flightSet => flightSet.Status)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new DigestProgress
        (
            rooms.Count(IsDone),
            rooms.Count,
            flights.Count(IsDone),
            flights.Count
        )
        {
            WaitingCount = rooms.Count(status => status == WorkStatus.Pending) + flights.Count(status => status == WorkStatus.Pending),
        };
    }



    /// <summary>
    /// A lookup is done when the site answered: with results, or that it has none to offer.
    /// </summary>
    private static bool IsDone(WorkStatus status)
    {
        return status is WorkStatus.Succeeded or WorkStatus.NotAvailable;
    }



    /// <summary>
    /// The flight sets the search's stays want in the run, each with the stay and the airport it
    /// leaves from.
    /// </summary>
    private IQueryable<WantedFlightSet> WantedFlightSets(Guid runId, Guid searchId)
    {
        return _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.RunId == runId && part.SearchMatrixId == searchId)
            .Join
            (
                _context.SearchItems,
                part => part.Id,
                item => item.MatrixRunId,
                (_, item) => item.Id
            )
            .Join
            (
                _context.SearchItemFlightSets,
                itemId => itemId,
                link => link.SearchItemId,
                (_, link) => link
            )
            .Join
            (
                _context.FlightSets,
                link => link.FlightSetId,
                flights => flights.Id,
                (link, flights) => new { link.SearchItemId, FlightSetId = flights.Id, flights.OriginAirportId }
            )
            .Join
            (
                _context.Airports,
                want => want.OriginAirportId,
                airport => airport.Id,
                (want, airport) => new WantedFlightSet
                {
                    SearchItemId = want.SearchItemId,
                    FlightSetId = want.FlightSetId,
                    OriginAirportCode = airport.Code,
                }
            );
    }



    private static FoundFare FareOf
    (
        WantedFlightSet want,
        FlightOption option,
        ILookup<(Guid OptionId, bool IsReturn), IEnumerable<FoundLeg>> flightsOf
    )
    {
        return new FoundFare
        {
            SearchItemId = want.SearchItemId,
            FlightSetId = want.FlightSetId,
            OriginAirportCode = want.OriginAirportCode,
            FareAmount = option.FareAmount,
            Outbound = LegsOf(flightsOf[(option.Id, false)]),
            Return = LegsOf(flightsOf[(option.Id, true)]),
        };
    }



    private static List<FoundLeg> LegsOf(IEnumerable<IEnumerable<FoundLeg>> directions)
    {
        return directions
            .SelectMany(legs => legs)
            .ToList();
    }



    private static FoundLeg LegOf(FlightLeg leg, Dictionary<string, string?> zones)
    {
        return new FoundLeg
        (
            leg.DepartureDate,
            leg.DepartureTime,
            leg.DepartureAirportCode,
            zones.GetValueOrDefault(leg.DepartureAirportCode),
            leg.ArrivalTime,
            leg.ArrivalAirportCode,
            zones.GetValueOrDefault(leg.ArrivalAirportCode),
            leg.IsOvernight
        );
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
                    category.Code,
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
            RoomResultId = row.Result.Id,
            RoomCategoryCode = row.RoomCategoryCode,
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
    /// One room result with the stay it was found for and its category's code and name.
    /// </summary>
    private sealed record RoomRow
    (
        Guid SearchItemId,
        Guid ResortId,
        DateOnly CheckIn,
        DateOnly CheckOut,
        string RoomCategoryCode,
        string RoomName,
        RoomResult Result
    );


    /// <summary>
    /// One flight set a stay of the search wants, with the airport it leaves from. It has settable
    /// members, not a constructor, so that a query built on it still translates to SQL.
    /// </summary>
    private sealed class WantedFlightSet
    {
        public required Guid SearchItemId { get; init; }



        public required Guid FlightSetId { get; init; }



        public required string OriginAirportCode { get; init; }
    }
}
