using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The round trips a run found, as the digest looks at them: each with its stops counted, and
/// without the ones that take longer than the search allows (DESIGN §4 and §7).
/// </summary>
public static class FareOptions
{
    /// <summary>
    /// The round trips that pass the search's limit on flight time, in the order given.
    /// </summary>
    /// <param name="fares">The round trips a run found.</param>
    /// <param name="maxFlightMinutes">
    /// The most minutes either direction may take, or <see langword="null"/> for no limit.
    /// </param>
    public static IReadOnlyList<FareOption> Of(IEnumerable<FoundFare> fares, int? maxFlightMinutes)
    {
        ArgumentNullException.ThrowIfNull(fares);

        return fares
            .Where(fare => FlightTime.IsWithin(MinutesOf(fare.Outbound), MinutesOf(fare.Return), maxFlightMinutes))
            .Select
            (
                fare => new FareOption
                (
                    fare.OriginAirportCode,
                    fare.FareAmount,
                    StopCountOf(fare.Outbound),
                    StopCountOf(fare.Return)
                )
            )
            .ToList();
    }



    /// <summary>
    /// The minutes a direction takes, or <see langword="null"/> when it is not known: the run
    /// stored no flights for it, or their times do not give a trip that ends after it starts.
    /// </summary>
    private static int? MinutesOf(IReadOnlyList<FoundLeg> legs)
    {
        if (legs.Count == 0)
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
    /// The stops of a direction: its flights less one.
    /// </summary>
    private static int StopCountOf(IReadOnlyList<FoundLeg> legs)
    {
        return Math.Max(0, legs.Count - 1);
    }
}
