using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// What the Price history screen's room and check-in pickers offer for one resort of one search:
/// only what was actually captured (DESIGN §12, Price history).
/// </summary>
public static class PriceHistoryOptions
{
    /// <summary>
    /// The pickers' entries.
    /// </summary>
    /// <param name="captured">Every room and check-in date that has a capture, in any order, repeats included.</param>
    /// <returns>
    /// Each room once, by name and then by id, and each check-in date once, earliest first. A room
    /// captured under more than one name is listed under the one that comes first.
    /// </returns>
    public static PriceHistoryOptionsResponse Of(IReadOnlyCollection<CapturedRoom> captured)
    {
        ArgumentNullException.ThrowIfNull(captured);

        var rooms = captured
            .GroupBy(room => room.RoomCategoryId)
            .Select
            (
                room => new PriceHistoryRoomOption
                (
                    room.Key,
                    room
                        .Select(entry => entry.Name)
                        .Order(StringComparer.Ordinal)
                        .First()
                )
            )
            .OrderBy(room => room.Name, StringComparer.Ordinal)
            .ThenBy(room => room.RoomCategoryId)
            .ToList();

        var checkIns = captured
            .Select(room => room.CheckIn)
            .Distinct()
            .Order()
            .ToList();

        return new PriceHistoryOptionsResponse(rooms, checkIns);
    }
}
