using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// A stored round trip as the Results screen shows it: each way's flights with their stops, the
/// time the trip takes and the wait between flights (DESIGN §6 and §7).
/// </summary>
public static class FlightOptions
{
    /// <summary>
    /// The round trip as the API answers it.
    /// </summary>
    /// <param name="option">The round trip, as the store read it.</param>
    public static FlightOptionResponse ResponseOf(StoredFlightOption option)
    {
        ArgumentNullException.ThrowIfNull(option);

        return new FlightOptionResponse
        (
            option.Id,
            option.FareAmount,
            DirectionOf(option.Outbound),
            DirectionOf(option.Return)
        );
    }



    /// <summary>
    /// The minutes from the first departure of a direction to its last arrival, layovers included.
    /// </summary>
    /// <param name="legs">The direction's flights, in the order they are flown.</param>
    /// <returns>
    /// <see langword="null"/> when there are no flights, when either end airport has no time zone, so
    /// the times cannot be compared (DESIGN §7), or when the times do not give a trip that ends after
    /// it starts.
    /// </returns>
    public static int? DurationOf(IReadOnlyList<FoundLeg> legs)
    {
        ArgumentNullException.ThrowIfNull(legs);

        if (legs.Count == 0 || legs[0].DepartureTimeZoneId is null || legs[^1].ArrivalTimeZoneId is null)
        {
            return null;
        }

        return FlightTime.MinutesOf
        (
            legs
                .Select
                (
                    leg => new LegTimes
                    (
                        leg.DepartureDate,
                        leg.DepartureTime,
                        leg.DepartureTimeZoneId,
                        leg.ArrivalTime,
                        leg.ArrivalTimeZoneId,
                        leg.IsOvernight
                    )
                )
                .ToList()
        );
    }



    /// <summary>
    /// The minutes between landing from one flight and leaving on the next, at the same airport.
    /// </summary>
    /// <remarks>
    /// Both times are wall-clock times at that airport. When the airport has a time zone, a change of
    /// its offset between the two (daylight saving) is taken out.
    /// </remarks>
    /// <param name="landed">The flight that lands.</param>
    /// <param name="next">The flight that leaves next.</param>
    /// <returns>
    /// <see langword="null"/> when the next flight leaves from another airport, or leaves before the
    /// first lands.
    /// </returns>
    public static int? LayoverOf(FoundLeg landed, FoundLeg next)
    {
        ArgumentNullException.ThrowIfNull(landed);
        ArgumentNullException.ThrowIfNull(next);

        if (!string.Equals(landed.ArrivalAirportCode, next.DepartureAirportCode, StringComparison.Ordinal))
        {
            return null;
        }

        var lands = landed
            .DepartureDate
            .AddDays(landed.IsOvernight ? 1 : 0)
            .ToDateTime(landed.ArrivalTime);
        var leaves = next.DepartureDate.ToDateTime(next.DepartureTime);
        var waited = leaves - lands;

        if (landed.ArrivalTimeZoneId is not null && TimeZoneInfo.TryFindSystemTimeZoneById(landed.ArrivalTimeZoneId, out var zone))
        {
            waited += zone.GetUtcOffset(lands) - zone.GetUtcOffset(leaves);
        }

        return waited >= TimeSpan.Zero
            ? (int)waited.TotalMinutes
            : null;
    }



    private static FlightDirectionResponse DirectionOf(StoredFlightDirection direction)
    {
        var times = direction
            .Legs
            .Select(leg => leg.Times)
            .ToList();

        return new FlightDirectionResponse
        (
            direction
                .Legs
                .Select((leg, index) => LegOf(leg, index + 1 < times.Count ? LayoverOf(leg.Times, times[index + 1]) : null))
                .ToList(),
            Math.Max(0, times.Count - 1),
            DurationOf(times),
            direction.IsOvernight
        );
    }



    private static FlightLegResponse LegOf(StoredFlightLeg leg, int? layoverMinutes)
    {
        return new FlightLegResponse
        (
            leg.Carrier,
            leg.FlightNumber,
            leg.OperatingCarrier,
            leg.CabinName,
            leg.Times.DepartureDate,
            leg.Times.DepartureTime,
            leg.Times.DepartureAirportCode,
            leg.Times.ArrivalTime,
            leg.Times.ArrivalAirportCode,
            leg.Times.IsOvernight,
            layoverMinutes
        );
    }
}
