using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;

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
    /// Reads the Flights step.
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
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(departureCode);
        ArgumentNullException.ThrowIfNull(gatewayCode);
        ArgumentNullException.ThrowIfNull(roomCategoryCode);

        itineraries = null;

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

        var read = new List<ScrapedItinerary>(cards.Count);

        for (var index = 0; index < cards.Count; index++)
        {
            if (!ItineraryReader.TryRead(cards[index], roomCategoryCode, out var itinerary, out var cardError))
            {
                error = $"Card {index + 1}: {cardError}";
                return false;
            }

            read.Add(itinerary);
        }

        itineraries = read;
        error = null;

        return true;
    }
}
