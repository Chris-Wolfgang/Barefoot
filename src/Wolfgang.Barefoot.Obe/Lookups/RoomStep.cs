using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Rooms;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Reads the Room step once the Vacation form has continued to it: waits for the room list and reads
/// every card through <see cref="RoomListReader"/> (DESIGN §3; docs/API-NOTES.md, "Room cards"). A
/// list that does not read is a <see cref="BookingSiteException"/>, never "no rooms".
/// </summary>
internal static class RoomStep
{
    /// <summary>How long the room list may take to load: a spinner shows first, then the cards.</summary>
    internal static readonly TimeSpan ListLimit = TimeSpan.FromSeconds(45);

    /// <summary>The pause after the first card shows, while the rest render.</summary>
    internal static readonly TimeSpan ListSettle = TimeSpan.FromMilliseconds(2500);



    /// <summary>
    /// Reads the room list.
    /// </summary>
    /// <param name="page">The page, on its way to the Room step.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>Every room, in page order.</returns>
    /// <exception cref="BookingSiteException">The room list does not read.</exception>
    /// <exception cref="TimeoutException">The room list did not load in time.</exception>
    public static async Task<IReadOnlyList<ScrapedRoom>> ReadAsync(IBookingPage page, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.WaitForSelectorAsync("the room list", ObeSelectors.RoomListReady, ListLimit, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(ListSettle, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var read = PageJson.Read<RoomCardsRead>
        (
            await page.ReadAsync(ObeScripts.RoomCards, cancellationToken).ConfigureAwait(false),
            "the room cards"
        );

        if (read.Unmatched > 0)
        {
            throw new BookingSiteException($"{read.Unmatched} category codes on the Room step are not on a card of their own.");
        }

        if (!RoomListReader.TryRead(read.Cards, out var rooms, out var error))
        {
            throw new BookingSiteException($"The room list does not read. {error}");
        }

        return rooms;
    }
}
