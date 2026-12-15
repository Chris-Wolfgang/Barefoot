using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads the date a flight leg shows (docs/API-NOTES.md, "Text formats and their traps"): the
/// weekday in full, a comma, the month's English three-letter abbreviation, the day in two digits,
/// a comma and the year, for example <c>Sunday, Aug 09, 2026</c>. It may be followed by
/// <c> - Overnight Flight</c>.
/// </summary>
/// <remarks>
/// The weekday must be the weekday of that date, so a page that shows the two out of step is an
/// error, never a guess at which is right (DESIGN §3; Barefoot#84).
/// </remarks>
public static class FlightDateText
{
    private static readonly ExactPattern Pattern = new
    (
        @"\A(?<weekday>Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday), "
        + @"(?<month>Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec) (?<day>[0-3][0-9]), "
        + @"(?<year>[0-9]{4})(?<overnight> - Overnight Flight)?\z"
    );



    /// <summary>
    /// Reads a leg's date.
    /// </summary>
    /// <param name="text">The text, for example <c>Sunday, Aug 16, 2026 - Overnight Flight</c>.</param>
    /// <param name="date">The date.</param>
    /// <param name="overnight">Whether the text says the flight is overnight.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly one date in that form, names a day the
    /// month does not have, or gives a weekday that is not the date's.
    /// </returns>
    public static bool TryParse(string? text, out DateOnly date, out bool overnight)
    {
        date = default;
        overnight = false;

        if (!Pattern.TryMatch(text, out var match))
        {
            return false;
        }

        var written = string.Concat
        (
            match.Groups["month"].Value,
            " ",
            match.Groups["day"].Value,
            " ",
            match.Groups["year"].Value
        );

        if (!DateOnly.TryParseExact(written, "MMM dd yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var read))
        {
            return false;
        }

        if (!string.Equals(read.DayOfWeek.ToString(), match.Groups["weekday"].Value, StringComparison.Ordinal))
        {
            return false;
        }

        date = read;
        overnight = match.Groups["overnight"].Success;

        return true;
    }
}
