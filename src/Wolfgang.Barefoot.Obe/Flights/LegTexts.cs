namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// The text of one flight leg's three parts, as the page renders them (docs/API-NOTES.md,
/// "Itinerary cards"). Each is the element's text with one line per rendered line.
/// </summary>
/// <param name="FlightNumberText">
/// The <c>flight-number-ui</c> text: the flight line, the date line and the cabin line.
/// </param>
/// <param name="DepartingText">The <c>departing-ui</c> text: <c>Departing:</c>, then the time and airport.</param>
/// <param name="ArrivingText">
/// The <c>arriving-ui</c> text: <c>Arriving:</c>, then the time and airport, then the operating
/// carrier when the site names one.
/// </param>
public sealed record LegTexts(string FlightNumberText, string DepartingText, string ArrivingText);
