using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts.Scraping;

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
    /// Reads a room list.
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
        ArgumentNullException.ThrowIfNull(cards);

        rooms = null;

        if (cards.Count == 0)
        {
            error = "The room list has no cards.";
            return false;
        }

        var read = new List<ScrapedRoom>(cards.Count);
        var codes = new HashSet<string>(StringComparer.Ordinal);

        for (var index = 0; index < cards.Count; index++)
        {
            if (!RoomCardReader.TryRead(cards[index], out var room, out var cardError))
            {
                error = $"Card {index + 1}: {cardError}";
                return false;
            }

            if (!codes.Add(room.CategoryCode))
            {
                error = $"Card {index + 1} repeats the category code {room.CategoryCode}.";
                return false;
            }

            read.Add(room);
        }

        rooms = read;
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
