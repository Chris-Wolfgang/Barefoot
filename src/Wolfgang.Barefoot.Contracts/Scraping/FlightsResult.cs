namespace Wolfgang.Barefoot.Contracts.Scraping;

/// <summary>
/// The body of <c>POST /runs/{id}/flight-sets/{f}/result</c>: the round trips the scraper found for
/// one flight set, that the site does not offer flights for it, or why the lookup failed (DESIGN §5,
/// ADR 0017 §9). Exactly one of <paramref name="Options"/>, <paramref name="Error"/> and
/// <paramref name="NotAvailable"/> is set.
/// </summary>
/// <param name="Attempt">The attempt token <c>claim</c> minted; a repeat with the same token is answered once (ADR 0012 §4).</param>
/// <param name="Options">The round trips, or <see langword="null"/> when the site showed none. An empty list means the site offered flights and listed no round trip.</param>
/// <param name="Error">What went wrong, or <see langword="null"/> when the lookup did not fail.</param>
/// <param name="NotAvailable">What the site said when it does not offer flights for the dates (beyond the booking horizon, for example), or <see langword="null"/>. The lookup is done and has not failed.</param>
public sealed record FlightsResult
(
    Guid Attempt,
    IReadOnlyList<ScrapedItinerary>? Options,
    string? Error,
    string? NotAvailable = null
);
