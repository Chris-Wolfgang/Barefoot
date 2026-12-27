namespace Wolfgang.Barefoot.Contracts.Scraping;

/// <summary>
/// A card the scraper skipped because its price was above the largest amount it believes,
/// $99,999.99 (Barefoot#916). The rest of the list is reported as usual, and each Admin is told.
/// </summary>
/// <param name="CardNumber">The card's place on the page, counted from 1.</param>
/// <param name="RoomCategoryCode">
/// The category code of the room the price is for: the room card's own code, or for a round trip
/// the room chosen to reach the Flights step.
/// </param>
/// <param name="PriceText">The price as the page wrote it, for example <c>$123,456.78</c>.</param>
public sealed record SkippedPrice
(
    int CardNumber,
    string RoomCategoryCode,
    string PriceText
);
