using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// What a row's airport button shows for one flight set: the fare range and the number of round
/// trips (DESIGN §12, Results).
/// </summary>
public static class FlightRange
{
    /// <summary>
    /// The range of one flight set.
    /// </summary>
    /// <param name="flightSetId">The flight set.</param>
    /// <param name="airportCode">The three-letter code of its departure airport.</param>
    /// <param name="fareAmounts">The airfare of every round trip of the set.</param>
    /// <returns>
    /// The lowest and the highest airfare and how many there are, or <see langword="null"/> when the
    /// set has no round trip: such an airport has no button.
    /// </returns>
    public static ResultFlightsResponse? Of(Guid flightSetId, string airportCode, IReadOnlyCollection<decimal> fareAmounts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(airportCode);
        ArgumentNullException.ThrowIfNull(fareAmounts);

        return fareAmounts.Count == 0
            ? null
            : new ResultFlightsResponse
            (
                flightSetId,
                airportCode,
                fareAmounts.Min(),
                fareAmounts.Max(),
                fareAmounts.Count
            );
    }



    /// <summary>
    /// The buttons of a row in the order they are shown: by airport code.
    /// </summary>
    /// <param name="ranges">The range of each flight set of the row, as <see cref="Of"/> gave it.</param>
    /// <returns>The ranges that have round trips.</returns>
    public static IReadOnlyList<ResultFlightsResponse> InOrder(IEnumerable<ResultFlightsResponse?> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);

        return ranges
            .OfType<ResultFlightsResponse>()
            .OrderBy(range => range.AirportCode, StringComparer.Ordinal)
            .ThenBy(range => range.FlightSetId)
            .ToList();
    }
}
