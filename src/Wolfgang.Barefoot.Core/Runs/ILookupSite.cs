using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The booking site as <c>bf-scraper</c> uses it: one lookup at a time, given what a claim asks for,
/// answering what the result call takes (ADR 0003; DESIGN §5). The scraper owns everything around
/// it: the pacing, the retries, the breaker, the stop and the calls to the API.
/// </summary>
/// <remarks>
/// A lookup that throws has failed, unless the scraper's token was cancelled, which is a stop and
/// is not reported. A wait on the page that runs out of time is a failure, not a cancellation
/// (Barefoot#87). The implementation is not called for two lookups at once.
/// </remarks>
public interface ILookupSite
{
    /// <summary>
    /// Looks up the rooms of one claimed lookup.
    /// </summary>
    /// <param name="lookup">The claimed lookup; its claim has been checked.</param>
    /// <param name="cancellationToken">Cancelled when the operator stops the scraper. It reaches every wait on the page.</param>
    /// <returns>
    /// The rooms the site showed, what the site said when it does not offer the stay, or the
    /// error that stopped the page being read, with the claim's attempt token.
    /// </returns>
    Task<RoomsResult> LookUpRoomsAsync(ClaimedLookup lookup, CancellationToken cancellationToken);



    /// <summary>
    /// Looks up the round trips of one claimed flight set.
    /// </summary>
    /// <param name="flightSet">The claimed flight set; its claim has been checked.</param>
    /// <param name="cancellationToken">Cancelled when the operator stops the scraper. It reaches every wait on the page.</param>
    /// <returns>
    /// The round trips the site showed, what the site said when it offers none, or the error that
    /// stopped the page being read, with the claim's attempt token.
    /// </returns>
    Task<FlightsResult> LookUpFlightsAsync(ClaimedFlightSet flightSet, CancellationToken cancellationToken);
}
