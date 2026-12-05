namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// How much of what a search wanted from a run is done, for the line of a digest that says so
/// (DESIGN §9). A lookup is done when the booking site answered it; one that failed or is still
/// waiting is not.
/// </summary>
/// <param name="RoomsDoneCount">How many of the search's room lookups are done.</param>
/// <param name="RoomsCount">How many room lookups the search wanted.</param>
/// <param name="FlightsDoneCount">How many of the search's flight lookups are done.</param>
/// <param name="FlightsCount">How many flight lookups the search wanted; zero without flights.</param>
public sealed record DigestProgress
(
    int RoomsDoneCount,
    int RoomsCount,
    int FlightsDoneCount,
    int FlightsCount
)
{
    /// <summary>
    /// How many of the search's room and flight lookups still wait for a result or an error. While
    /// it is above zero the search's work in the run is not settled, and no digest is made of it.
    /// </summary>
    public int WaitingCount { get; init; }
}
