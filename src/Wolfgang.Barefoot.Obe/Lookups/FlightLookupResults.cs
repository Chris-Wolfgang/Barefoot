using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Flights;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Turns how a flight-set lookup went into the <see cref="FlightsResult"/> the scraper posts
/// (ADR 0003; DESIGN §6): the round trips it read, or one sentence that says why there are none
/// (Barefoot#85, Barefoot#87). A lookup the operator cancelled posts nothing, so it is tried again
/// on resume.
/// </summary>
public static class FlightLookupResults
{
    /// <summary>
    /// The result of a claim that cannot be typed into the site, before the page is touched.
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <returns>A result with the error, or <see langword="null"/> when the claim is sound.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="flightSet"/> is <see langword="null"/>.</exception>
    public static FlightsResult? Refused(ClaimedFlightSet flightSet)
    {
        // Stryker disable once Statement : ClaimChecks.TryCheck throws the same ArgumentNullException for flightSet, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(flightSet);

        return ClaimChecks.TryCheck(flightSet, out var error)
            ? null
            : new FlightsResult(flightSet.Attempt, Options: null, error);
    }



    /// <summary>
    /// The result of the Flights step the page showed.
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <param name="roomCategoryCode">The room chosen to reach the step.</param>
    /// <param name="texts">The step's texts.</param>
    /// <returns>
    /// The round trips, with any card skipped for a total above $99,999.99 named (Barefoot#916), or
    /// the error that stopped them being read.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static FlightsResult Read(ClaimedFlightSet flightSet, string roomCategoryCode, ItineraryListTexts texts)
    {
        ArgumentNullException.ThrowIfNull(flightSet);
        // Stryker disable once Statement : ItineraryListReader.TryRead throws the same ArgumentNullException for roomCategoryCode, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(roomCategoryCode);
        // Stryker disable once Statement : ItineraryListReader.TryRead throws the same ArgumentNullException for texts, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(texts);

        if (!ItineraryListReader.TryRead
            (
                texts,
                flightSet.DepartureAirportCode,
                flightSet.GatewayAirportCode,
                roomCategoryCode,
                out var itineraries,
                out var skipped,
                out var error
            ))
        {
            return new FlightsResult(flightSet.Attempt, Options: null, error);
        }

        return skipped.Count == 0
            ? new FlightsResult(flightSet.Attempt, itineraries, Error: null)
            : new FlightsResult(flightSet.Attempt, itineraries, Error: null, SkippedPrices: skipped);
    }



    /// <summary>
    /// The result of a lookup that threw.
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <param name="exception">What the lookup threw.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// A result with the error, or <see langword="null"/> when the operator cancelled the lookup
    /// (<see cref="LookupEndings.Of"/>): nothing is posted for it.
    /// </returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static FlightsResult? Failed(ClaimedFlightSet flightSet, Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flightSet);
        // Stryker disable once Statement : LookupEndings.Of throws the same ArgumentNullException for exception, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(exception);

        return LookupEndings.Of(exception, cancellationToken) == LookupEnding.Cancelled
            ? null
            : new FlightsResult(flightSet.Attempt, Options: null, LookupEndings.Describe(exception));
    }
}
