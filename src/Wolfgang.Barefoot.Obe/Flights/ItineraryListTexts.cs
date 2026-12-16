namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// The texts of the Flights step: its heading, its count line and every itinerary card
/// (docs/API-NOTES.md, "Itinerary cards").
/// </summary>
/// <param name="HeadingText">The heading, for example <c>PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)</c>.</param>
/// <param name="CountText">The count line, for example <c>50 ROUNDTRIPS MATCHING YOUR PREFERENCES</c>.</param>
/// <param name="Cards">Every itinerary card, in page order, or <see langword="null"/> when the page gave none.</param>
public sealed record ItineraryListTexts(string HeadingText, string CountText, IReadOnlyList<ItineraryTexts>? Cards);
