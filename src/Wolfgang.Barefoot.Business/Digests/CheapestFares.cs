using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The airfare a digest shows beside a room: the cheapest round trip from each departure airport,
/// among those that pass the search's limit on stops (DESIGN §4 and §9).
/// </summary>
public static class CheapestFares
{
    /// <summary>
    /// The cheapest airfare per departure airport, cheapest first; airports with the same fare in
    /// the order of their codes.
    /// </summary>
    /// <param name="options">Every round trip found for the stay, from every departure airport.</param>
    /// <param name="maxStopCount">
    /// The most stops either direction may have, or <see langword="null"/> for no limit.
    /// </param>
    /// <returns>One price per airport that has a round trip within the limit; empty when none has.</returns>
    public static IReadOnlyList<DigestFlightPrice> PerAirport(IEnumerable<FareOption> options, int? maxStopCount)
    {
        ArgumentNullException.ThrowIfNull(options);

        return options
            .Where(option => IsWithin(option, maxStopCount))
            .GroupBy(option => option.AirportCode, StringComparer.Ordinal)
            .Select(airport => new DigestFlightPrice(airport.Key, airport.Min(option => option.FareAmount)))
            .OrderBy(price => price.FareAmount)
            .ThenBy(price => price.AirportCode, StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// A round trip is within the limit when neither its way out nor its way back has more stops.
    /// </summary>
    private static bool IsWithin(FareOption option, int? maxStopCount)
    {
        return maxStopCount is not { } most
            || (option.OutboundStopCount <= most && option.ReturnStopCount <= most);
    }
}
