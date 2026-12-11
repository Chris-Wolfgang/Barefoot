using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// The error codes of the price history (DESIGN §12, Price history).
/// </summary>
public static class PriceHistoryErrors
{
    /// <summary>
    /// A price history was asked for a resort the search does not look at. Its arguments are the
    /// search's id and the resort's id.
    /// </summary>
    public static readonly ErrorCode ResortNotSearched =
        new("price_history.resort_not_searched", 404, "Search {0} does not look at resort {1}.");
}
