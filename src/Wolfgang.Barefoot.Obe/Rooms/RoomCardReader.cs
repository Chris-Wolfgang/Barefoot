using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Rooms;

/// <summary>
/// Builds a <see cref="ScrapedRoom"/> from the texts of a room card. Every text is read exactly,
/// and the card has to make sense as a whole: a sold-out card shows no price and no rooms left, and
/// any other card shows a price. A card that does not is an error, and nothing is built from it
/// (DESIGN §3; Barefoot#84, Barefoot#85).
/// </summary>
/// <remarks>
/// The card does not show a room's view, type or features: they are the Room step's filters
/// (docs/API-NOTES.md, open point 1), so they are left empty here.
/// </remarks>
public static class RoomCardReader
{
    /// <summary>
    /// The text of a sold-out card.
    /// </summary>
    internal const string SoldOutText = "SOLD OUT for your dates";

    /// <summary>
    /// The error of a card whose price is above <see cref="MoneyText.MaxAmount"/>, where the card
    /// cannot be skipped.
    /// </summary>
    internal const string PriceAboveCapError = "The price is above $99,999.99, more than any price the site shows.";

    private const string PricePrefix = "Room All\u2013Inclusive Price: ";

    private static readonly ExactPattern NamePattern = new(@"\A[^\s](?:[^\r\n]*[^\s])?\z");

    private static readonly ExactPattern LevelPattern = new(@"\A(?<level>[A-Z][a-z]+(?: [A-Z][a-z]+)*) Level\z");

    private static readonly ExactPattern CodePattern = new(@"\A[A-Z0-9]{2,3}\z");



    /// <summary>
    /// Reads a room card. A card whose price is above <see cref="MoneyText.MaxAmount"/> is an error
    /// here; <see cref="TryRead(RoomCardTexts, out ScrapedRoom?, out string?, out string?)"/> tells
    /// it apart instead.
    /// </summary>
    /// <param name="texts">The card's texts.</param>
    /// <param name="room">The room, when the card was read.</param>
    /// <param name="error">What could not be read, when the card was not.</param>
    /// <returns><see langword="true"/> when the card was read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="texts"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        RoomCardTexts texts,
        [NotNullWhen(true)] out ScrapedRoom? room,
        [NotNullWhen(false)] out string? error
    )
    {
        if (!TryRead(texts, out room, out var priceAboveCap, out error))
        {
            return false;
        }

        // A card read without a price above the cap always has its room.
        if (priceAboveCap is not null || room is null)
        {
            error = PriceAboveCapError;
            return false;
        }

        return true;
    }



    /// <summary>
    /// Reads a room card, and tells a card whose price is above <see cref="MoneyText.MaxAmount"/>
    /// apart from one that does not read: such a card is skipped, not an error (Barefoot#916). The
    /// rest of the card still has to read.
    /// </summary>
    /// <param name="texts">The card's texts.</param>
    /// <param name="room">The room, when the card was read and its price is believed.</param>
    /// <param name="priceAboveCap">
    /// The price text, without its label, when the card read but its price is above the cap; the
    /// card is then to be skipped and <paramref name="room"/> is <see langword="null"/>.
    /// </param>
    /// <param name="error">What could not be read, when the card was not.</param>
    /// <returns>
    /// <see langword="true"/> when the card was read: exactly one of <paramref name="room"/> and
    /// <paramref name="priceAboveCap"/> is set.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="texts"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        RoomCardTexts texts,
        out ScrapedRoom? room,
        out string? priceAboveCap,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(texts);

        room = null;
        priceAboveCap = null;

        if (!NamePattern.TryMatch(texts.Name, out _))
        {
            error = "The room has no name on one line.";
            return false;
        }

        if (!LevelPattern.TryMatch(texts.LevelText, out var level))
        {
            error = "The category level is not '<level> Level'.";
            return false;
        }

        if (!CodePattern.TryMatch(texts.CodeText, out _))
        {
            error = "The category code is not two or three capital letters and digits.";
            return false;
        }

        if (!TryReadAvailability(texts, out var amount, out var soldOut, out var roomsLeft, out priceAboveCap, out error))
        {
            return false;
        }

        if (priceAboveCap is not null)
        {
            return true;
        }

        room = new ScrapedRoom
        (
            texts.CodeText,
            texts.Name,
            level.Groups["level"].Value,
            amount,
            soldOut,
            roomsLeft,
            View: null,
            Type: null,
            Features: []
        );

        return true;
    }



    private static bool TryReadAvailability
    (
        RoomCardTexts texts,
        out decimal? amount,
        out bool soldOut,
        out int? roomsLeft,
        out string? priceAboveCap,
        [NotNullWhen(false)] out string? error
    )
    {
        amount = null;
        priceAboveCap = null;
        soldOut = string.Equals(texts.StatusText, SoldOutText, StringComparison.Ordinal);
        roomsLeft = null;

        if (soldOut)
        {
            if (texts.PriceText is not null)
            {
                error = "The card is sold out and still shows a price.";
                return false;
            }

            error = null;
            return true;
        }

        if (texts.StatusText is not null)
        {
            if (!CountText.TryParseRoomsLeft(texts.StatusText, out var left))
            {
                error = "The availability is neither sold out nor a count of rooms left.";
                return false;
            }

            roomsLeft = left;
        }

        if (texts.PriceText is null)
        {
            error = "The card is not sold out and shows no price.";
            return false;
        }

        var money = texts.PriceText.StartsWith(PricePrefix, StringComparison.Ordinal)
            ? texts.PriceText[PricePrefix.Length..]
            : texts.PriceText;

        if (!MoneyText.TryParse(money, out var read))
        {
            if (MoneyText.IsAboveMaxAmount(money))
            {
                priceAboveCap = money;
                error = null;
                return true;
            }

            error = "The price is not one amount in dollars.";
            return false;
        }

        amount = read;
        error = null;

        return true;
    }
}
