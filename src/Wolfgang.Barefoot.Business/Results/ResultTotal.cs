using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// The total of a results row: the room, plus the cheapest airfare of any departure airport when
/// the row has flights (DESIGN §12, Results).
/// </summary>
/// <param name="Amount">The total: the room alone, or the room with the cheapest airfare.</param>
/// <param name="AirportCode">
/// The departure airport the airfare is from, or <see langword="null"/> when the total is the room
/// alone.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ResultTotal(decimal Amount, string? AirportCode)
{
    /// <summary>
    /// The total of a row.
    /// </summary>
    /// <param name="roomAmount">The room's price alone.</param>
    /// <param name="flights">
    /// The fare range of each departure airport that has round trips; empty for a search without
    /// flights and for a row none was found for.
    /// </param>
    /// <returns>
    /// The room with the cheapest airfare of any airport; of airports with the same cheapest
    /// airfare, the one whose code comes first.
    /// </returns>
    public static ResultTotal Of(decimal roomAmount, IReadOnlyCollection<ResultFlightsResponse> flights)
    {
        ArgumentNullException.ThrowIfNull(flights);

        if (flights.Count == 0)
        {
            return new ResultTotal(roomAmount, AirportCode: null);
        }

        var cheapest = flights
            .OrderBy(range => range.CheapestFareAmount)
            .ThenBy(range => range.AirportCode, StringComparer.Ordinal)
            .First();

        return new ResultTotal(roomAmount + cheapest.CheapestFareAmount, cheapest.AirportCode);
    }
}
