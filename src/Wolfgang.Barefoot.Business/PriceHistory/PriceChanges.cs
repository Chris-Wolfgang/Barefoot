using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// How each point of a price history moved against the one before it (DESIGN §12, Price history).
/// </summary>
public static class PriceChanges
{
    /// <summary>
    /// The captures with their changes.
    /// </summary>
    /// <param name="captures">The captures, oldest first (<see cref="PriceCaptures.Of"/>).</param>
    /// <param name="withAirfare">
    /// Whether a departure airport was asked for: the change is then of the total, otherwise of the
    /// room price.
    /// </param>
    /// <returns>
    /// The same captures in the same order. Each one that has a price carries its price less that
    /// of the latest earlier capture that has one; the first with a price, and every one without,
    /// carries no change.
    /// </returns>
    public static IReadOnlyList<PriceCaptureResponse> Of(IEnumerable<PriceCaptureResponse> captures, bool withAirfare)
    {
        ArgumentNullException.ThrowIfNull(captures);

        var changed = new List<PriceCaptureResponse>();
        decimal? before = null;

        foreach (var capture in captures)
        {
            var price = withAirfare ? capture.TotalAmount : capture.RoomAmount;

            changed.Add(capture with { ChangeAmount = price - before });

            before = price ?? before;
        }

        return changed;
    }
}
