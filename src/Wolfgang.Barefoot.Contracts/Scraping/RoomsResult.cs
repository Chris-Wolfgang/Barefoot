using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Contracts.Scraping;

/// <summary>
/// The body of <c>POST /runs/{id}/requests/{r}/result</c>: what the scraper found for one room
/// lookup, that the site does not offer the stay, or why the lookup failed (DESIGN §5, ADR 0017 §9).
/// Exactly one of <paramref name="Rooms"/>, <paramref name="Error"/> and
/// <paramref name="NotAvailable"/> is set.
/// </summary>
/// <param name="Attempt">The attempt token <c>claim</c> minted; a repeat with the same token is answered once (ADR 0012 §4).</param>
/// <param name="Rooms">The room cards, or <see langword="null"/> when the site showed none. An empty list means the site offered the stay and listed no room.</param>
/// <param name="Error">What went wrong, or <see langword="null"/> when the lookup did not fail.</param>
/// <param name="NotAvailable">What the site said when it does not offer the stay (a resort that is offline, for example), or <see langword="null"/>. The lookup is done and has not failed.</param>
/// <param name="SkippedPrices">
/// The room cards left out of <paramref name="Rooms"/> because their price was above $99,999.99
/// (Barefoot#916), or <see langword="null"/> when none was. Set only with <paramref name="Rooms"/>;
/// left out of the body when <see langword="null"/>.
/// </param>
public sealed record RoomsResult
(
    Guid Attempt,
    IReadOnlyList<ScrapedRoom>? Rooms,
    string? Error,
    string? NotAvailable = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<SkippedPrice>? SkippedPrices = null
);
