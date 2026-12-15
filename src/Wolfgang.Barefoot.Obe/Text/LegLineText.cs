using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads the lines of one flight leg (docs/API-NOTES.md, "Itinerary cards"): the flight line
/// <c>American Airlines Flight # 1252</c>, the cabin line <c>Standard Economy (Q)</c>, the time and
/// airport <c>06:00 AM Philadelphia Intl Arpt (PHL)</c>, and the operating carrier
/// <c>Flight operated by American Airlines |</c>.
/// </summary>
/// <remarks>
/// Each line is read exactly or not at all (DESIGN §3; Barefoot#84). The date line is
/// <see cref="FlightDateText"/>'s.
/// </remarks>
public static class LegLineText
{
    private static readonly ExactPattern FlightPattern = new
    (
        @"\A(?<carrier>[^\s](?:.*[^\s])?) Flight # (?<number>[1-9][0-9]{0,4})\z"
    );

    private static readonly ExactPattern CabinPattern = new
    (
        @"\A(?<cabin>[^\s](?:.*[^\s])?) \((?<fare>[A-Z])\)\z"
    );

    private static readonly ExactPattern TimeAndAirportPattern = new
    (
        @"\A(?<clock>[0-9]{1,2}:[0-9]{2} ?(?:AM|PM)) (?<airport>[^\s].*)\z"
    );

    private static readonly ExactPattern OperatedByPattern = new
    (
        @"\AFlight operated by (?<carrier>[^\s](?:.*[^\s|])?) \|\z"
    );



    /// <summary>
    /// Reads the flight line.
    /// </summary>
    /// <param name="text">The text, for example <c>JetBlue Airways Flight # 1263</c>.</param>
    /// <param name="carrier">The marketing carrier, for example <c>JetBlue Airways</c>.</param>
    /// <param name="number">The flight number, 1 to 99999.</param>
    /// <returns><see langword="false"/> when the text is not exactly a carrier, <c> Flight # </c> and a number.</returns>
    public static bool TryParseFlight(string? text, out string carrier, out int number)
    {
        carrier = string.Empty;
        number = 0;

        if (!FlightPattern.TryMatch(text, out var match))
        {
            return false;
        }

        carrier = match.Groups["carrier"].Value;
        number = int.Parse(match.Groups["number"].Value, NumberStyles.None, CultureInfo.InvariantCulture);

        return true;
    }



    /// <summary>
    /// Reads the cabin line.
    /// </summary>
    /// <param name="text">The text, for example <c>Standard Economy (Q)</c>.</param>
    /// <param name="cabin">The cabin's name as shown, for example <c>Standard Economy</c>.</param>
    /// <param name="fareCode">The one-letter fare code, for example <c>Q</c>.</param>
    /// <returns><see langword="false"/> when the text is not exactly a name and one capital letter in parentheses.</returns>
    public static bool TryParseCabin(string? text, out string cabin, out string fareCode)
    {
        cabin = string.Empty;
        fareCode = string.Empty;

        if (!CabinPattern.TryMatch(text, out var match))
        {
            return false;
        }

        cabin = match.Groups["cabin"].Value;
        fareCode = match.Groups["fare"].Value;

        return true;
    }



    /// <summary>
    /// Reads a departure or an arrival: the local time, then the airport.
    /// </summary>
    /// <param name="text">The text, for example <c>06:00 AM Philadelphia Intl Arpt (PHL)</c>.</param>
    /// <param name="time">The local time, read by <see cref="ClockText"/>.</param>
    /// <param name="airportName">The airport's name, read by <see cref="AirportText"/>.</param>
    /// <param name="airportCode">The airport's code, read by <see cref="AirportText"/>.</param>
    /// <returns><see langword="false"/> when either part is not exactly what its reader reads.</returns>
    public static bool TryParseTimeAndAirport(string? text, out TimeOnly time, out string airportName, out string airportCode)
    {
        time = default;
        airportName = string.Empty;
        airportCode = string.Empty;

        if (!TimeAndAirportPattern.TryMatch(text, out var match)
            || !ClockText.TryParse(match.Groups["clock"].Value, out var readTime)
            || !AirportText.TryParse(match.Groups["airport"].Value, out var readName, out var readCode))
        {
            return false;
        }

        time = readTime;
        airportName = readName;
        airportCode = readCode;

        return true;
    }



    /// <summary>
    /// Reads the operating carrier.
    /// </summary>
    /// <param name="text">The text, for example <c>Flight operated by American Airlines |</c>.</param>
    /// <param name="carrier">The operating carrier, for example <c>American Airlines</c>.</param>
    /// <returns><see langword="false"/> when the text is not exactly that sentence ending in <c> |</c>.</returns>
    public static bool TryParseOperatedBy(string? text, out string carrier)
    {
        carrier = string.Empty;

        if (!OperatedByPattern.TryMatch(text, out var match))
        {
            return false;
        }

        carrier = match.Groups["carrier"].Value;

        return true;
    }
}
