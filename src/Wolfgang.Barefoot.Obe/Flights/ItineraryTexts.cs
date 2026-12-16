namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// The texts of one itinerary card: a round trip with its room-and-flights total
/// (docs/API-NOTES.md, "Itinerary cards").
/// </summary>
/// <param name="PriceText">The <c>room-flight-price</c> text, for example <c>$15,750.66</c>.</param>
/// <param name="Outbound">The outbound direction.</param>
/// <param name="Return">The return direction.</param>
public sealed record ItineraryTexts(string PriceText, DirectionTexts Outbound, DirectionTexts Return);
