using System.Globalization;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Selectors;

/// <summary>
/// Every selector Obe uses on the booking site, in one place (docs/API-NOTES.md; Barefoot#85). When
/// the site changes, this is the file that changes.
/// </summary>
/// <remarks>
/// A selector that holds a value is built only from a value that has been checked first: a resort
/// code, an airport code or a date. Nothing typed by a person reaches a selector or the page
/// unchecked.
/// </remarks>
public static class ObeSelectors
{
    /// <summary>The resort list on the Vacation form.</summary>
    public const string ResortSelect = "select[name='rstCode']";

    /// <summary>The Check-In Date field: clicked, then <c>Enter</c>, it opens the calendar.</summary>
    public const string CheckInField = "text=Check-In Date";

    /// <summary>The flights choice that goes without flights.</summary>
    public const string NoFlightsChoice = "text=No, thank you";

    /// <summary>The form's Continue button.</summary>
    public const string ContinueButton = "role=button[name='CONTINUE']";

    /// <summary>Text the Room step shows once its room list has loaded.</summary>
    public const string RoomListReady = "text=Category Code";

    /// <summary>The form that shows the chosen dates once the calendar has closed.</summary>
    public const string DatesForm = "#datesForm";



    /// <summary>The choice to include flights on the Vacation form.</summary>
    public const string YesFlightsChoice = "text=Yes, please";

    /// <summary>The Room Details button <see cref="ObeScripts.MarkRoomDetails"/> has marked.</summary>
    public const string MarkedRoomDetails = "[data-barefoot-pick='room-details']";

    /// <summary>The button on the room details that goes on to the Flights step.</summary>
    public const string SelectRoomAndContinue = "text=SELECT ROOM & CONTINUE";

    /// <summary>The address of the room details, as a glob.</summary>
    public const string RoomDetailsAddress = "**/room-details/**";

    /// <summary>The address of the Flights step, as a glob.</summary>
    public const string FlightsAddress = "**/itineraries/**";

    /// <summary>The two radio buttons that choose flights or no flights.</summary>
    public const string FlightsChoice = "input[name='flightsForm.airIncluded']";

    /// <summary>The field the departure city is typed into.</summary>
    public const string DepartureGatewayInput = "input[name='flightsForm.departureGateway']";

    /// <summary>Every itinerary card on the Flights step.</summary>
    public const string ItineraryCards = "[data-testid^='card-itinerary-']";

    /// <summary>The room-and-flights total on an itinerary card.</summary>
    public const string ItineraryPrice = "[data-testid='room-flight-price']";

    /// <summary>A direction's stop count on an itinerary card.</summary>
    public const string ItineraryStops = "[data-testid='itinerary-stops']";

    /// <summary>A direction's overnight mark on an itinerary card.</summary>
    public const string ItineraryOvernight = "[data-testid='itinerary-overnight']";

    /// <summary>The summary of an itinerary card, clicked to show its legs.</summary>
    public const string ItinerarySummary = "[data-testid='card-itinerary-summary-ui']";

    /// <summary>The outbound legs of an itinerary card.</summary>
    public const string OutboundLegs = "[data-testid='departing-details-ui']";

    /// <summary>The return legs of an itinerary card.</summary>
    public const string ReturnLegs = "[data-testid='returning-details-ui']";

    /// <summary>One leg.</summary>
    public const string Leg = "[data-testid='detail-card-ui']";

    /// <summary>A leg's flight, date and cabin lines.</summary>
    public const string LegFlightNumber = "[data-testid='flight-number-ui']";

    /// <summary>A leg's departure.</summary>
    public const string LegDeparting = "[data-testid='departing-ui']";

    /// <summary>A leg's arrival and operating carrier.</summary>
    public const string LegArriving = "[data-testid='arriving-ui']";

    /// <summary>The address of the Vacation form, where every lookup starts (docs/API-NOTES.md, "The steps of the site").</summary>
    public static readonly Uri VacationPage = new("https://obe.sandals.com/room/");

    private static readonly ExactPattern ResortCodePattern = new(@"\A[A-Z0-9]{1,32}\z");

    private static readonly ExactPattern AirportCodePattern = new(@"\A[A-Z]{3}\z");



    /// <summary>
    /// The calendar's cell for a day.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <returns>The selector, for example <c>div[role=button][data-testid='calendar-cell-ui'][data-date='2026-08-09']</c>.</returns>
    public static string CalendarCell(DateOnly day) =>
        string.Create
        (
            CultureInfo.InvariantCulture,
            $"div[role=button][data-testid='calendar-cell-ui'][data-date='{day:yyyy-MM-dd}']"
        );



    /// <summary>
    /// The calendar's cell for a day, only when it is shown: the calendar is open on that day.
    /// </summary>
    /// <param name="day">The day.</param>
    /// <returns>The selector.</returns>
    public static string VisibleCalendarCell(DateOnly day) => CalendarCell(day) + " >> visible=true";



    /// <summary>
    /// The option of the resort list for a resort.
    /// </summary>
    /// <param name="resortCode">The resort code.</param>
    /// <returns>The selector, for example <c>select[name='rstCode'] option[value='SLU']</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="resortCode"/> is not a resort code (<see cref="ResortOptionValue"/>).</exception>
    public static string ResortOption(string resortCode) => $"{ResortSelect} option[value='{ResortOptionValue(resortCode)}']";



    /// <summary>
    /// The suggestion to click after typing a departure city.
    /// </summary>
    /// <param name="airportCode">The airport's three-letter code.</param>
    /// <returns>The selector, for example <c>[role=option][data-key='PHL']</c>.</returns>
    /// <exception cref="ArgumentException"><paramref name="airportCode"/> is not three capital letters.</exception>
    public static string AirportOption(string airportCode)
    {
        if (!IsAirportCode(airportCode))
        {
            throw new ArgumentException("An airport code is three capital letters.", nameof(airportCode));
        }

        return $"[role=option][data-key='{airportCode}']";
    }



    /// <summary>
    /// Checks a resort code before it is chosen in <see cref="ResortSelect"/>.
    /// </summary>
    /// <param name="resortCode">The resort code, the option's value.</param>
    /// <returns><paramref name="resortCode"/>, unchanged.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="resortCode"/> is not 1 to 32 capital letters and digits, the form and the
    /// longest a site code is stored with.
    /// </exception>
    public static string ResortOptionValue(string resortCode)
    {
        if (!IsResortCode(resortCode))
        {
            throw new ArgumentException("A resort code is 1 to 32 capital letters and digits.", nameof(resortCode));
        }

        return resortCode;
    }



    /// <summary>
    /// Whether a value is an airport code: three capital letters.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    internal static bool IsAirportCode(string? value) => AirportCodePattern.TryMatch(value, out _);



    /// <summary>
    /// Whether a value is a resort code: 1 to 32 capital letters and digits.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    internal static bool IsResortCode(string? value) => ResortCodePattern.TryMatch(value, out _);
}
