using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Rooms;

/// <summary>
/// Reads the whole room list of one lookup: every card through <see cref="RoomCardReader"/>, and
/// the list as a whole (DESIGN §3; Barefoot#85). A list with no cards, a card that does not read,
/// or two cards with the same category code is an error for the lookup, and no rooms are reported
/// from it.
/// </summary>
public static class RoomListReader
{
    /// <summary>
    /// Reads a room list. A card whose price is above <see cref="MoneyText.MaxAmount"/> is an error
    /// for the lookup here; the overload with skipped prices skips it instead.
    /// </summary>
    /// <param name="cards">The texts of every card on the page, in page order.</param>
    /// <param name="rooms">The rooms, in page order, when the list was read.</param>
    /// <param name="error">What could not be read, when the list was not.</param>
    /// <returns><see langword="true"/> when the list was read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cards"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        IReadOnlyList<RoomCardTexts> cards,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedRoom>? rooms,
        [NotNullWhen(false)] out string? error
    )
    {
        return TryRead(cards, isToSkip: false, out rooms, out _, out error);
    }



    /// <summary>
    /// Reads a room list, skipping each card whose price is above <see cref="MoneyText.MaxAmount"/>
    /// (Barefoot#916): the rest of the list is read as usual, and the skipped cards are named. A
    /// skipped card still has to read otherwise, and its category code still counts towards the
    /// repeat check.
    /// </summary>
    /// <param name="cards">The texts of every card on the page, in page order.</param>
    /// <param name="rooms">The rooms, in page order, when the list was read.</param>
    /// <param name="skipped">The cards skipped for their price, in page order; empty when none was.</param>
    /// <param name="error">What could not be read, when the list was not.</param>
    /// <returns><see langword="true"/> when the list was read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cards"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        IReadOnlyList<RoomCardTexts> cards,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedRoom>? rooms,
        out IReadOnlyList<SkippedPrice> skipped,
        [NotNullWhen(false)] out string? error
    )
    {
        return TryRead(cards, isToSkip: true, out rooms, out skipped, out error);
    }



    private static bool TryRead
    (
        IReadOnlyList<RoomCardTexts> cards,
        bool isToSkip,
        [NotNullWhen(true)] out IReadOnlyList<ScrapedRoom>? rooms,
        out IReadOnlyList<SkippedPrice> skipped,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(cards);

        rooms = null;
        skipped = [];

        if (cards.Count == 0)
        {
            error = "The room list has no cards.";
            return false;
        }

        var read = new List<ScrapedRoom>(cards.Count);
        var left = new List<SkippedPrice>();
        var codes = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < cards.Count; index++)
        {
            if (!RoomCardReader.TryRead(cards[index], out var room, out var priceAboveCap, out var cardError))
            {
                error = $"Card {index + 1}: {cardError}";
                return false;
            }

            var code = cards[index].CodeText;

            if (!codes.Add(code))
            {
                error = $"Card {index + 1} repeats the category code {code}.";
                return false;
            }

            if (priceAboveCap is not null)
            {
                if (!isToSkip)
                {
                    error = $"Card {index + 1}: {RoomCardReader.PriceAboveCapError}";
                    return false;
                }

                left.Add(new SkippedPrice(index + 1, code, priceAboveCap));
                continue;
            }

            read.Add(room!);
        }

        rooms = read;
        skipped = left;
        error = null;

        return true;
    }



    /// <summary>
    /// Chooses the room to take to the Flights step: the cheapest one that is not sold out, the
    /// lower category code first on a tie. The list of flights does not depend on the room
    /// (docs/API-NOTES.md, "Reaching the Flights step"), so any priced room will do; choosing by a
    /// fixed rule keeps two runs alike.
    /// </summary>
    /// <param name="rooms">The rooms of a lookup.</param>
    /// <returns>The room, or <see langword="null"/> when every room is sold out.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="rooms"/> is <see langword="null"/>.</exception>
    public static ScrapedRoom? RoomToReachFlights(IEnumerable<ScrapedRoom> rooms)
    {
        ArgumentNullException.ThrowIfNull(rooms);

        return rooms
            .Where(room => !room.IsSoldOut && room.TotalAmount is not null)
            .OrderBy(room => room.TotalAmount)
            .ThenBy(room => room.CategoryCode, StringComparer.Ordinal)
            .FirstOrDefault();
    }
}
