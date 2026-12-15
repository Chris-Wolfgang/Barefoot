namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// The texts of one direction of a round trip (docs/API-NOTES.md, "Itinerary cards").
/// </summary>
/// <param name="StopsText">The <c>itinerary-stops</c> text, for example <c>1 Stop</c>.</param>
/// <param name="OvernightText">
/// The <c>itinerary-overnight</c> text, <c>- Overnight</c>, or <see langword="null"/> when the card
/// has no such element for this direction.
/// </param>
/// <param name="Legs">The direction's legs, in the order the card shows them.</param>
public sealed record DirectionTexts(string StopsText, string? OvernightText, IReadOnlyList<LegTexts> Legs);
