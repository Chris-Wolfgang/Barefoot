namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// When one flight of a direction leaves and lands, as the booking site gave it: wall-clock times
/// at each airport, with the airport's time zone when the catalog knows it.
/// </summary>
/// <param name="DepartureDate">The date the flight departs, at the departure airport.</param>
/// <param name="DepartureTime">The time the flight departs, at the departure airport.</param>
/// <param name="DepartureTimeZoneId">
/// The IANA time zone of the departure airport, or <see langword="null"/> when it has none.
/// </param>
/// <param name="ArrivalTime">The time the flight lands, at the arrival airport.</param>
/// <param name="ArrivalTimeZoneId">
/// The IANA time zone of the arrival airport, or <see langword="null"/> when it has none.
/// </param>
/// <param name="IsOvernight">Whether the site marks the flight as arriving the next day.</param>
public sealed record LegTimes
(
    DateOnly DepartureDate,
    TimeOnly DepartureTime,
    string? DepartureTimeZoneId,
    TimeOnly ArrivalTime,
    string? ArrivalTimeZoneId,
    bool IsOvernight
);
