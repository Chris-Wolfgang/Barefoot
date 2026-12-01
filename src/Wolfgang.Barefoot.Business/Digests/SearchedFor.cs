using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// What a run looked up for a search, as resolved for that run: the first line of a digest's
/// "What was searched".
/// </summary>
/// <param name="FirstCheckIn">The first check-in date of the run's window.</param>
/// <param name="LastCheckIn">The last check-in date of the run's window.</param>
/// <param name="NightCount">The nights of the stay.</param>
/// <param name="AdultCount">The adults.</param>
/// <param name="ChildCount">The children.</param>
/// <param name="InfantCount">The infants.</param>
/// <param name="DepartureAirportCodes">The departure airports, or none when the search has no flights.</param>
/// <param name="Cabin">The cabin, or <see langword="null"/> when the search has no flights.</param>
public sealed record SearchedFor
(
    DateOnly FirstCheckIn,
    DateOnly LastCheckIn,
    int NightCount,
    int AdultCount,
    int ChildCount,
    int InfantCount,
    IReadOnlyList<string> DepartureAirportCodes,
    Cabin? Cabin
);
