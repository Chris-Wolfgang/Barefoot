using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// Builds a <see cref="ScrapedLeg"/> from the text of a leg's three parts. Every line is read by
/// its exact reader; a part with a line too many, a line too few or a line its reader refuses makes
/// the whole leg an error, and nothing is built from what could be read (DESIGN §3; Barefoot#84,
/// Barefoot#85).
/// </summary>
/// <remarks>
/// When the arrival names no operating carrier, the leg is taken to be operated by the carrier it
/// is sold under: airlines name an operating carrier only when it is another one.
/// </remarks>
public static class LegReader
{
    private static readonly char[] LineBreaks = ['\n'];



    /// <summary>
    /// Reads a leg.
    /// </summary>
    /// <param name="texts">The text of the leg's three parts.</param>
    /// <param name="leg">The leg, when every part was read.</param>
    /// <param name="error">What could not be read, when a part was not.</param>
    /// <returns><see langword="true"/> when every part was read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="texts"/> is <see langword="null"/>.</exception>
    public static bool TryRead
    (
        LegTexts texts,
        [NotNullWhen(true)] out ScrapedLeg? leg,
        [NotNullWhen(false)] out string? error
    )
    {
        ArgumentNullException.ThrowIfNull(texts);

        leg = null;

        var flight = Lines(texts.FlightNumberText);

        if (flight.Length != 3)
        {
            error = $"The flight part has {flight.Length} lines, not 3.";
            return false;
        }

        if (!LegLineText.TryParseFlight(flight[0], out var carrier, out var number))
        {
            error = "The flight line is not a carrier and a flight number.";
            return false;
        }

        if (!FlightDateText.TryParse(flight[1], out var date, out var overnight))
        {
            error = "The date line is not a date.";
            return false;
        }

        if (!LegLineText.TryParseCabin(flight[2], out var cabin, out var fareCode))
        {
            error = "The cabin line is not a cabin and a fare code.";
            return false;
        }

        if (!TryReadStop(texts.DepartingText, "Departing:", allowOperator: false, out var departure, out error))
        {
            return false;
        }

        if (!TryReadStop(texts.ArrivingText, "Arriving:", allowOperator: true, out var arrival, out error))
        {
            return false;
        }

        leg = new ScrapedLeg
        (
            carrier,
            number.ToString(CultureInfo.InvariantCulture),
            arrival.Operator ?? carrier,
            cabin,
            fareCode,
            date,
            departure.Time,
            departure.AirportCode,
            arrival.Time,
            arrival.AirportCode,
            overnight
        );
        error = null;

        return true;
    }



    private static bool TryReadStop
    (
        string text,
        string heading,
        bool allowOperator,
        out Stop stop,
        [NotNullWhen(false)] out string? error
    )
    {
        stop = default;

        var lines = Lines(text);
        var most = allowOperator ? 3 : 2;

        if (lines.Length < 2 || lines.Length > most)
        {
            error = $"The '{heading}' part has {lines.Length} lines, not {(allowOperator ? "2 or 3" : "2")}.";
            return false;
        }

        if (!string.Equals(lines[0], heading, StringComparison.Ordinal))
        {
            error = $"The '{heading}' part does not start with '{heading}'.";
            return false;
        }

        if (!LegLineText.TryParseTimeAndAirport(lines[1], out var time, out _, out var code))
        {
            error = $"The '{heading}' line is not a time and an airport.";
            return false;
        }

        string? operatedBy = null;

        if (lines.Length == 3 && !LegLineText.TryParseOperatedBy(lines[2], out operatedBy))
        {
            error = "The operating-carrier line is not 'Flight operated by <carrier> |'.";
            return false;
        }

        stop = new Stop(time, code, operatedBy);
        error = null;

        return true;
    }



    /// <summary>
    /// Splits rendered text into its lines, without the carriage returns a browser may add.
    /// </summary>
    private static string[] Lines(string? text) =>
        text is null
            ? []
            : text
                .ReplaceLineEndings("\n")
                .Split(LineBreaks);



    private readonly record struct Stop(TimeOnly Time, string AirportCode, string? Operator);
}
