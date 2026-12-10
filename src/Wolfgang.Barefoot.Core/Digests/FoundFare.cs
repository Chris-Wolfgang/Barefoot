namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One round trip a run found for a stay a search wanted, as a digest reads it: where it leaves
/// from, what it costs, and the flights each way.
/// </summary>
public sealed record FoundFare
{
    /// <summary>The search's want for the stay (<see cref="FoundRoom.SearchItemId"/>).</summary>
    public required Guid SearchItemId { get; init; }



    /// <summary>
    /// The flight set the round trip belongs to. A digest does not read it; the Results screen
    /// pages a set's round trips by it (DESIGN §6).
    /// </summary>
    public Guid FlightSetId { get; init; }



    /// <summary>The departure airport the round trip starts from.</summary>
    public required string OriginAirportCode { get; init; }



    /// <summary>The airfare of the round trip.</summary>
    public required decimal FareAmount { get; init; }



    /// <summary>The flights of the way out, in the order they are flown.</summary>
    public required IReadOnlyList<FoundLeg> Outbound { get; init; }



    /// <summary>The flights of the way back, in the order they are flown.</summary>
    public required IReadOnlyList<FoundLeg> Return { get; init; }
}
