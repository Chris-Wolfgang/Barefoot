using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Rooms;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Turns how a room lookup went into the <see cref="RoomsResult"/> the scraper posts (ADR 0003):
/// the rooms it read, or one sentence that says why there are none (DESIGN §3; Barefoot#85,
/// Barefoot#87). A lookup the operator cancelled posts nothing, so it is tried again on resume.
/// </summary>
public static class RoomLookupResults
{
    /// <summary>
    /// The result of a claim that cannot be typed into the site, before the page is touched.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <returns>A result with the error, or <see langword="null"/> when the claim is sound.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lookup"/> is <see langword="null"/>.</exception>
    public static RoomsResult? Refused(ClaimedLookup lookup)
    {
        // Stryker disable once Statement : ClaimChecks.TryCheck throws the same ArgumentNullException for lookup, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(lookup);

        return ClaimChecks.TryCheck(lookup, out var error)
            ? null
            : new RoomsResult(lookup.Attempt, Rooms: null, error);
    }



    /// <summary>
    /// The result of a room list the page showed.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <param name="cards">The texts of every card on the page, in page order.</param>
    /// <returns>
    /// The rooms, with any card skipped for a price above $99,999.99 named (Barefoot#916), or the
    /// error that stopped them being read.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static RoomsResult Read(ClaimedLookup lookup, IReadOnlyList<RoomCardTexts> cards)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        // Stryker disable once Statement : RoomListReader.TryRead throws the same ArgumentNullException for cards, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(cards);

        if (!RoomListReader.TryRead(cards, out var rooms, out var skipped, out var error))
        {
            return new RoomsResult(lookup.Attempt, Rooms: null, error);
        }

        return skipped.Count == 0
            ? new RoomsResult(lookup.Attempt, rooms, Error: null)
            : new RoomsResult(lookup.Attempt, rooms, Error: null, SkippedPrices: skipped);
    }



    /// <summary>
    /// The result of a lookup that threw.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <param name="exception">What the lookup threw.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// A result with the error, or <see langword="null"/> when the operator cancelled the lookup
    /// (<see cref="LookupEndings.Of"/>): nothing is posted for it.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static RoomsResult? Failed(ClaimedLookup lookup, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        // Stryker disable once Statement : LookupEndings.Of throws the same ArgumentNullException for exception, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(exception);

        return LookupEndings.Of(exception, cancellationToken) == LookupEnding.Cancelled
            ? null
            : new RoomsResult(lookup.Attempt, Rooms: null, LookupEndings.Describe(exception));
    }
}
