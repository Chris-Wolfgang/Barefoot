namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// One flight of a found round trip: when and where it leaves and lands, in wall-clock times at
/// each airport, with the airport's time zone when the catalog has one (DESIGN §7).
/// </summary>
/// <param name="DepartureDate">The date the flight departs, at the departure airport.</param>
/// <param name="DepartureTime">The time the flight departs, at the departure airport.</param>
/// <param name="DepartureAirportCode">The airport the flight leaves from.</param>
/// <param name="DepartureTimeZoneId">That airport's IANA time zone, or <see langword="null"/> when it has none or is not in the catalog.</param>
/// <param name="ArrivalTime">The time the flight lands, at the arrival airport.</param>
/// <param name="ArrivalAirportCode">The airport the flight lands at.</param>
/// <param name="ArrivalTimeZoneId">That airport's IANA time zone, or <see langword="null"/> when it has none or is not in the catalog.</param>
/// <param name="IsOvernight">Whether the site marks the flight as arriving the next day.</param>
public sealed record FoundLeg
(
    DateOnly DepartureDate,
    TimeOnly DepartureTime,
    string DepartureAirportCode,
    string? DepartureTimeZoneId,
    TimeOnly ArrivalTime,
    string ArrivalAirportCode,
    string? ArrivalTimeZoneId,
    bool IsOvernight
);
