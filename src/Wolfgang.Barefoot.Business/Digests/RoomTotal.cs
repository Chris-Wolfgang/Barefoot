using System.Runtime.InteropServices;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The price a digest shows large on a room card: the room, plus the cheapest airfare when the
/// search includes flights (DESIGN §9), and the search's limit on that price (DESIGN §4).
/// </summary>
/// <param name="Amount">The total: the room alone, or the room with the cheapest airfare.</param>
/// <param name="Note">
/// What the total includes beyond the room, for example "with flights from PHL";
/// <see langword="null"/> when it is the room alone.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct RoomTotal(decimal Amount, string? Note)
{
    /// <summary>
    /// The total of a room.
    /// </summary>
    /// <param name="roomAmount">The room's price alone.</param>
    /// <param name="fares">
    /// The airfare per departure airport, cheapest first (<see cref="DigestRoom.Flights"/>); empty
    /// when the search includes no flights or none was found.
    /// </param>
    public static RoomTotal Of(decimal roomAmount, IReadOnlyList<DigestFlightPrice> fares)
    {
        ArgumentNullException.ThrowIfNull(fares);

        if (fares.Count == 0)
        {
            return new RoomTotal(roomAmount, Note: null);
        }

        var cheapest = fares[0];

        return new RoomTotal(roomAmount + cheapest.FareAmount, $"with flights from {cheapest.AirportCode}");
    }



    /// <summary>
    /// Whether the total is within the most the search wants to pay.
    /// </summary>
    /// <param name="maxTotalAmount">The limit, or <see langword="null"/> for none.</param>
    public bool IsWithin(decimal? maxTotalAmount)
    {
        return maxTotalAmount is not { } most || Amount <= most;
    }
}
