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
    /// Reads an itinerary card.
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
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(roomCategoryCode);

        itinerary = null;

        if (!MoneyText.TryParse(texts.PriceText, out var total))
        {
            error = "The room-and-flights total is not one amount in dollars.";
            return false;
        }

        if (!TryReadDirection(texts.Outbound, "outbound", out var outbound, out error)
            || !TryReadDirection(texts.Return, "return", out var back, out error))
        {
            return false;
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
