using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Business.PriceHistory;

/// <summary>
/// The points of a price history: one per run, oldest first, each with its total (DESIGN §12,
/// Price history). A run whose lookup failed is a point with no prices, so the chart shows a gap
/// there.
/// </summary>
public static class PriceCaptures
{
    /// <summary>
    /// The captures of one room on one check-in date.
    /// </summary>
    /// <param name="prices">What each run read, in any order.</param>
    /// <returns>
    /// One capture per price, oldest first; captures of the same instant stay in the order given.
    /// The total is the room plus the airfare, and is missing when either is.
    /// </returns>
    public static IReadOnlyList<PriceCaptureResponse> Of(IEnumerable<CapturedPrice> prices)
    {
        ArgumentNullException.ThrowIfNull(prices);

        return prices
            .OrderBy(price => price.CapturedUtc)
            .Select
            (
                price => new PriceCaptureResponse
                (
                    price.CapturedUtc,
                    price.RoomAmount,
                    price.CheapestFareAmount,
                    price.RoomAmount + price.CheapestFareAmount,
                    ChangeAmount: null
                )
            )
            .ToList();
    }
}
