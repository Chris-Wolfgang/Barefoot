namespace Wolfgang.Barefoot.Contracts.Searches;

/// <summary>
/// What a search would add to a run, worked out without saving it: the search editor's footer and
/// the dates its window resolves to (DESIGN §12, Search editor; Barefoot#69, #66).
/// </summary>
/// <param name="FirstCheckIn">
/// The first check-in date a run would look up today, or <see langword="null"/> when the window is
/// not complete yet or has passed.
/// </param>
/// <param name="LastCheckIn">The last check-in date, or <see langword="null"/> like <paramref name="FirstCheckIn"/>.</param>
/// <param name="WindowPassed">Whether the one-time window has passed, so a run would skip the search.</param>
/// <param name="ResortCount">How many of its resorts a run would look up: the online ones.</param>
/// <param name="CheckInCount">How many check-in dates a run would look up.</param>
/// <param name="RoomLookupCount">Resorts × check-in dates: the room lookups.</param>
/// <param name="AirportCount">How many departure airports a run would look up flights from; zero without flights.</param>
/// <param name="FlightLookupCount">The flight lookups; zero without flights.</param>
/// <param name="SecondsPerLookup">
/// How long one lookup is taken to last: the most recent run's average, or the pause between two
/// lookups when no run has one yet.
/// </param>
/// <param name="EstimatedMinutes">The minutes the search adds to a run, rounded up.</param>
/// <param name="OfflineResorts">
/// The names of its resorts the booking site does not list now, which a run would skip, in name order.
/// </param>
public sealed record SearchPreviewResponse
(
    DateOnly? FirstCheckIn,
    DateOnly? LastCheckIn,
    bool WindowPassed,
    int ResortCount,
    int CheckInCount,
    int RoomLookupCount,
    int AirportCount,
    int FlightLookupCount,
    decimal SecondsPerLookup,
    int EstimatedMinutes,
    IReadOnlyList<string> OfflineResorts
);
