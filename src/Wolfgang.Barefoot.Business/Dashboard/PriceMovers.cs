using Wolfgang.Barefoot.Contracts.Dashboard;

namespace Wolfgang.Barefoot.Business.Dashboard;

/// <summary>
/// The Dashboard's Biggest movers list: the rooms whose price moved most between the caller's last
/// two runs (DESIGN §12).
/// </summary>
public static class PriceMovers
{
    /// <summary>
    /// The biggest movers.
    /// </summary>
    /// <param name="changes">Every room both runs priced, with its change, in any order.</param>
    /// <param name="count">The most rooms to list.</param>
    /// <returns>
    /// The rooms whose price changed, the largest change first whether a drop or a rise; of rooms
    /// that moved by the same amount, a drop before a rise, then by resort name, check-in and room
    /// name. A room whose price did not change is not a mover.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="count"/> is negative.</exception>
    public static IReadOnlyList<PriceMoverResponse> Biggest(IEnumerable<PriceMoverResponse> changes, int count)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        return changes
            .Where(change => change.ChangeAmount != 0m)
            .OrderByDescending(change => Math.Abs(change.ChangeAmount))
            .ThenBy(change => change.ChangeAmount)
            .ThenBy(change => change.ResortName, StringComparer.Ordinal)
            .ThenBy(change => change.CheckIn)
            .ThenBy(change => change.RoomName, StringComparer.Ordinal)
            .Take(count)
            .ToList();
    }
}
