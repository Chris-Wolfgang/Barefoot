using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// An <see cref="ILookupSite"/> whose answers a test writes, which records every lookup it was
/// asked for in order. No browser and no site is involved.
/// </summary>
/// <param name="rooms">Answers a room lookup; it may throw, as a page would.</param>
/// <param name="flights">Answers a flight set; it may throw, as a page would.</param>
public sealed class ScriptedLookupSite
(
    Func<ClaimedLookup, CancellationToken, Task<RoomsResult>> rooms,
    Func<ClaimedFlightSet, CancellationToken, Task<FlightsResult>> flights
) : ILookupSite
{
    private readonly List<ClaimedLookup> _roomLookups = [];

    private readonly List<ClaimedFlightSet> _flightLookups = [];



    /// <summary>Every room lookup asked for, one entry per try.</summary>
    public IReadOnlyList<ClaimedLookup> RoomLookups => _roomLookups;



    /// <summary>Every flight set asked for, one entry per try.</summary>
    public IReadOnlyList<ClaimedFlightSet> FlightLookups => _flightLookups;



    /// <summary>
    /// The room answer of a test that expects no room lookup: asked for one, it throws.
    /// </summary>
    public static Func<ClaimedLookup, CancellationToken, Task<RoomsResult>> NoRoomLookupExpected { get; } =
        (lookup, _) => throw new InvalidOperationException($"No room lookup was expected, but request {lookup.RequestId} was asked for.");



    /// <summary>
    /// The flight answer of a test that expects no flight set: asked for one, it throws.
    /// </summary>
    public static Func<ClaimedFlightSet, CancellationToken, Task<FlightsResult>> NoFlightSetExpected { get; } =
        (flightSet, _) => throw new InvalidOperationException($"No flight set was expected, but flight set {flightSet.FlightSetId} was asked for.");



    /// <summary>
    /// A site that finds no room and no round trip for every lookup: an empty list of each.
    /// </summary>
    public static ScriptedLookupSite FindingNothing()
    {
        return new ScriptedLookupSite
        (
            (lookup, _) => Task.FromResult(new RoomsResult(lookup.Attempt, [], Error: null)),
            (flightSet, _) => Task.FromResult(new FlightsResult(flightSet.Attempt, [], Error: null))
        );
    }



    /// <inheritdoc />
    public Task<RoomsResult> LookUpRoomsAsync(ClaimedLookup lookup, CancellationToken cancellationToken)
    {
        _roomLookups.Add(lookup);

        return rooms(lookup, cancellationToken);
    }



    /// <inheritdoc />
    public Task<FlightsResult> LookUpFlightsAsync(ClaimedFlightSet flightSet, CancellationToken cancellationToken)
    {
        _flightLookups.Add(flightSet);

        return flights(flightSet, cancellationToken);
    }
}
