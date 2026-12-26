using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// Builds a <see cref="ScrapedItinerary"/> from the texts of an itinerary card. Every text is read
/// exactly, and each direction has to hold together: at least one leg, the stop count one less than
/// the legs, and each leg leaving from the airport the one before it reached. A card that does not
/// is an error, and nothing is built from it (DESIGN §3; Barefoot#84, Barefoot#85).
/// </summary>
public static class ItineraryReader
{
    /// <summary>
    /// The text of an overnight direction's mark.
    /// </summary>
    internal const string OvernightText = "- Overnight";

    /// <summary>
    /// The error of a card whose total is above <see cref="MoneyText.MaxAmount"/>, where the card
    /// cannot be skipped.
    /// </summary>
    internal const string TotalAboveCapError = "The room-and-flights total is above $99,999.99, more than any price the site shows.";



    /// <summary>
    /// Reads an itinerary card. A card whose total is above <see cref="MoneyText.MaxAmount"/> is an
    /// error here; the overload with <c>totalAboveCap</c> tells it apart instead.
    /// </summary>
    /// <param name="texts">The card's texts.</param>
    /// <param name="roomCategoryCode">
    /// The category code of the room chosen to reach the Flights step; the card's total is that
    /// room's price plus the flights (DESIGN §6).
    /// </param>
    /// <param name="itinerary">The itinerary, when the card was read.</param>
    /// <param name="error">What could not be read, when the card was not.</param>
    /// <returns><see langword="true"/> when the card was read.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="texts"/> or <paramref name="roomCategoryCode"/> is <see langword="null"/>.
    /// </exception>
    public static bool TryRead
    (
        ItineraryTexts texts,
        string roomCategoryCode,
        [NotNullWhen(true)] out ScrapedItinerary? itinerary,
        [NotNullWhen(false)] out string? error
    )
    {
        if (!TryRead(texts, roomCategoryCode, out itinerary, out var totalAboveCap, out error))
        {
            return false;
        }

        // A card read without a total above the cap always has its itinerary.
        if (totalAboveCap is not null || itinerary is null)
        {
            error = TotalAboveCapError;
            return false;
        }

        return true;
    }



    /// <summary>
    /// Reads an itinerary card, and tells a card whose total is above
    /// <see cref="MoneyText.MaxAmount"/> apart from one that does not read: such a card is skipped,
    /// not an error (Barefoot#916). The rest of the card still has to read.
    /// </summary>
    /// <param name="texts">The card's texts.</param>
    /// <param name="roomCategoryCode">
    /// The category code of the room chosen to reach the Flights step; the card's total is that
    /// room's price plus the flights (DESIGN §6).
    /// </param>
    /// <param name="itinerary">The itinerary, when the card was read and its total is believed.</param>
    /// <param name="totalAboveCap">
    /// The total as the page wrote it, when the card read but its total is above the cap; the card
    /// is then to be skipped and <paramref name="itinerary"/> is <see langword="null"/>.
    /// </param>
    /// <param name="error">What could not be read, when the card was not.</param>
    /// <returns>
    /// <see langword="true"/> when the card was read: exactly one of <paramref name="itinerary"/>
    /// and <paramref name="totalAboveCap"/> is set.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="texts"/> or <paramref name="roomCategoryCode"/> is <see langword="null"/>.
    /// </exception>
    public static bool TryRead
    (
        ItineraryTexts texts,
        string roomCategoryCode,
        out ScrapedItinerary? itinerary,
        out string? totalAboveCap,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(roomCategoryCode);

        itinerary = null;
        totalAboveCap = null;

        var isRead = MoneyText.TryParse(texts.PriceText, out var total);

        if (!isRead && !MoneyText.IsAboveMaxAmount(texts.PriceText))
        {
            error = "The room-and-flights total is not one amount in dollars.";
            return false;
        }

        if (!TryReadDirection(texts.Outbound, "outbound", out var outbound, out error)
            || !TryReadDirection(texts.Return, "return", out var back, out error))
        {
            return false;
        }

        if (!isRead)
        {
            totalAboveCap = texts.PriceText;
            return true;
        }

        itinerary = new ScrapedItinerary(total, roomCategoryCode, outbound, back);

        return true;
    }



    private static bool TryReadDirection
    (
        DirectionTexts? texts,
        string which,
        [NotNullWhen(true)] out ScrapedDirection? direction,
        [NotNullWhen(false)] out string? error
    )
    {
        direction = null;

        if (texts?.Legs is not { Count: > 0 } legTexts)
        {
            error = $"The {which} direction has no legs.";
            return false;
        }

        if (!CountText.TryParseStops(texts.StopsText, out var stops))
        {
            error = $"The {which} stops are not a count of stops.";
            return false;
        }

        if (stops != legTexts.Count - 1)
        {
            error = $"The {which} direction says {stops} stops and has {legTexts.Count} legs.";
            return false;
        }

        if (texts.OvernightText is not null && !string.Equals(texts.OvernightText, OvernightText, StringComparison.Ordinal))
        {
            error = $"The {which} overnight mark is not '{OvernightText}'.";
            return false;
        }

        var legs = new List<ScrapedLeg>(legTexts.Count);

        for (var index = 0; index < legTexts.Count; index++)
        {
            if (!LegReader.TryRead(legTexts[index], out var leg, out var legError))
            {
                error = $"Leg {index + 1} of the {which} direction: {legError}";
                return false;
            }

            if (index > 0 && !string.Equals(legs[index - 1].ArrivalAirportCode, leg.DepartureAirportCode, StringComparison.Ordinal))
            {
                error = $"Leg {index + 1} of the {which} direction leaves {leg.DepartureAirportCode}, "
                    + $"not {legs[index - 1].ArrivalAirportCode} where leg {index} arrived.";
                return false;
            }

            legs.Add(leg);
        }

        direction = new ScrapedDirection(legs, texts.OvernightText is not null);
        error = null;

        return true;
    }
}
