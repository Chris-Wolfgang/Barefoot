using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Obe;

/// <summary>
/// The booking site as the run host sees it: one lookup at a time, each answered with the body the
/// scraper posts to the API's result endpoint (DESIGN §5; ADR 0003). The host needs to know
/// nothing of the browser. <see cref="BookingSite"/> is the one implementation.
/// </summary>
/// <remarks>
/// <para>
/// Every lookup ends in exactly one of these ways:
/// </para>
/// <list type="bullet">
/// <item><description>read: the result holds the rooms, or the round trips, in page order;</description></item>
/// <item><description>
/// not available: the result's <c>NotAvailable</c> says what the site does not offer, such as a
/// resort it no longer lists (an offline resort). The lookup is done and has not failed
/// (ADR 0017 §9);
/// </description></item>
/// <item><description>
/// failed: the result's <c>Error</c> says why, as <c>Kind: message</c>. A page that does not look as
/// expected fails this way, never as "no rooms" (Barefoot#85), and so does a claim the site cannot
/// be asked yet (see <see cref="LookUpRoomsAsync"/>);
/// </description></item>
/// <item><description>
/// cancelled: the operator's token was cancelled, and <see cref="OperationCanceledException"/>
/// leaves the call. Nothing is posted, so the lookup is tried again on resume.
/// </description></item>
/// </list>
/// <para>
/// Lookups are paced, retried and counted by the breaker inside: the host posts the result, then
/// checks <see cref="IsBreakerTripped"/> and, when it is, aborts the run with
/// <see cref="LastFailureKind"/> and the failed result's error as the reason.
/// </para>
/// </remarks>
public interface IBookingSite : IAsyncDisposable
{
    /// <summary>
    /// Whether enough lookups have failed in a row that the run must stop. Once it has, every
    /// further lookup throws <see cref="InvalidOperationException"/>.
    /// </summary>
    bool IsBreakerTripped { get; }



    /// <summary>
    /// The kind of trouble the last failed lookup met, for the run's abort, or
    /// <see langword="null"/> when no lookup has failed or the kind cannot be told.
    /// </summary>
    AbortKind? LastFailureKind { get; }



    /// <summary>
    /// Looks up every room the site offers for a stay.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// The result to post. A claim the site cannot be asked yet fails before the page is touched:
    /// a code or date that does not check out (Barefoot#85), or guests other than two adults,
    /// because how the site's form chooses guests has not been captured (docs/API-NOTES.md, open
    /// point 3).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="lookup"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The breaker has tripped.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<RoomsResult> LookUpRoomsAsync(ClaimedLookup lookup, CancellationToken cancellationToken);



    /// <summary>
    /// Looks up every round trip the site offers from a departure airport to a resort's gateway,
    /// reached through the cheapest available room (docs/API-NOTES.md, "Reaching the Flights step").
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// The result to post. It is not available when the site does not list the resort or every
    /// room is sold out, since no room then leads to the flights. A claim the site cannot be asked
    /// yet fails before the page is touched: a code or date that does not check out, guests other
    /// than two adults, or a cabin other than economy, because where the site's form chooses a cabin
    /// has not been captured (docs/API-NOTES.md, open point 4).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="flightSet"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The breaker has tripped.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<FlightsResult> LookUpFlightsAsync(ClaimedFlightSet flightSet, CancellationToken cancellationToken);
}
