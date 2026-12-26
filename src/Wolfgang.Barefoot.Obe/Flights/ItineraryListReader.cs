using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// Reads the whole Flights step of one lookup (DESIGN §3; Barefoot#85). The heading has to name the
/// departure and gateway airports the lookup asked for, the count line has to match the cards that
/// were read, and every card has to read through <see cref="ItineraryReader"/>. Otherwise the
/// lookup is an error and no itinerary is reported from it.
/// </summary>
public static class ItineraryListReader
{
    /// <summary>
    /// Reads the Flights step. A card whose total is above <see cref="MoneyText.MaxAmount"/> is an
    /// error for the lookup here; the overload with skipped prices skips it instead.
    /// </summary>
    /// <param name="texts">The step's texts.</param>
    /// <param name="departureCode">The departure airport the lookup asked for.</param>
    /// <param name="gatewayCode">The gateway airport of the resort the lookup asked about.</param>
    /// <param name="roomCategoryCode">The room chosen to reach the step.</param>
    /// <param name="itineraries">The itineraries, in page order, when the step was read.</param>
    /// <param name="error">What could not be read, when the step was not.</param>
    /// <returns><see langword="true"/> when the step was read.</returns>
    /// <exception cref="ArgumentNullException">An argument other than an out parameter is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        ItineraryListTexts texts,
        string departureCode,
        string gatewayCode,
        string roomCategoryCode,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedItinerary>? itineraries,
        [NotNullWhen(false)] out string? error
    )
    {
        return TryRead(texts, departureCode, gatewayCode, roomCategoryCode, isToSkip: false, out itineraries, out _, out error);
    }



    /// <summary>
    /// Reads the Flights step, skipping each card whose total is above
    /// <see cref="MoneyText.MaxAmount"/> (Barefoot#916): the rest of the cards are read as usual,
    /// and the skipped ones are named. A skipped card still has to read otherwise, and still counts
    /// towards the page's round-trip count.
    /// </summary>
    /// <param name="texts">The step's texts.</param>
    /// <param name="departureCode">The departure airport the lookup asked for.</param>
    /// <param name="gatewayCode">The gateway airport of the resort the lookup asked about.</param>
    /// <param name="roomCategoryCode">The room chosen to reach the step.</param>
    /// <param name="itineraries">The itineraries, in page order, when the step was read.</param>
    /// <param name="skipped">The cards skipped for their total, in page order; empty when none was.</param>
    /// <param name="error">What could not be read, when the step was not.</param>
    /// <returns><see langword="true"/> when the step was read.</returns>
    /// <exception cref="ArgumentNullException">An argument other than an out parameter is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        ItineraryListTexts texts,
        string departureCode,
        string gatewayCode,
        string roomCategoryCode,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedItinerary>? itineraries,
        out IReadOnlyList<SkippedPrice> skipped,
        [NotNullWhen(false)] out string? error
    )
    {
        return TryRead(texts, departureCode, gatewayCode, roomCategoryCode, isToSkip: true, out itineraries, out skipped, out error);
    }



    private static bool TryRead
    (
        ItineraryListTexts texts,
        string departureCode,
        string gatewayCode,
        string roomCategoryCode,
        bool isToSkip,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedItinerary>? itineraries,
        out IReadOnlyList<SkippedPrice> skipped,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(departureCode);
        ArgumentNullException.ThrowIfNull(gatewayCode);
        ArgumentNullException.ThrowIfNull(roomCategoryCode);

        itineraries = null;
        skipped = [];

        if (!FlightsPageText.TryParseHeading(texts.HeadingText, out var shownDeparture, out var shownGateway))
        {
            error = "The Flights heading is not two airports.";
            return false;
        }

        if (!string.Equals(shownDeparture, departureCode, StringComparison.Ordinal)
            || !string.Equals(shownGateway, gatewayCode, StringComparison.Ordinal))
        {
            error = $"The Flights step is for {shownDeparture} to {shownGateway}, not {departureCode} to {gatewayCode}.";
            return false;
        }

        if (!FlightsPageText.TryParseCount(texts.CountText, out var count))
        {
            error = "The round-trip count is not a count.";
            return false;
        }

        var cards = texts.Cards ?? [];

        if (cards.Count != count)
        {
            error = $"The page says {count} round trips and {cards.Count} cards were read.";
            return false;
        }

        return TryReadCards(cards, roomCategoryCode, isToSkip, out itineraries, out skipped, out error);
    }



    private static bool TryReadCards
    (
        IReadOnlyList<ItineraryTexts> cards,
        string roomCategoryCode,
        bool isToSkip,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedItinerary>? itineraries,
        out IReadOnlyList<SkippedPrice> skipped,
        [NotNullWhen(false)] out string? error
    )
    {
        itineraries = null;
        skipped = [];

        var read = new List<ScrapedItinerary>(cards.Count);
        var left = new List<SkippedPrice>();

        for (var index = 0; index < cards.Count; index++)
        {
            if (!ItineraryReader.TryRead(cards[index], roomCategoryCode, out var itinerary, out var totalAboveCap, out var cardError))
            {
                error = $"Card {index + 1}: {cardError}";
                return false;
            }

            if (totalAboveCap is not null)
            {
                if (!isToSkip)
                {
                    error = $"Card {index + 1}: {ItineraryReader.TotalAboveCapError}";
                    return false;
                }

                left.Add(new SkippedPrice(index + 1, roomCategoryCode, totalAboveCap));
                continue;
            }

            read.Add(itinerary!);
        }

        itineraries = read;
        skipped = left;
        error = null;

        return true;
    }
}
