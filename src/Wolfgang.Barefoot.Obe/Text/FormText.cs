using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads what the Vacation form shows back after it is filled in (docs/API-NOTES.md, "The Vacation
/// form"), so the driver can check it chose what it meant to: a calendar cell's
/// <c>aria-label</c>, such as <c>Sunday, August 9, 2026</c>, and the departure airport suggestion,
/// such as <c>PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)</c> (Barefoot#85).
/// </summary>
public static class FormText
{
    private static readonly ExactPattern CellLabelPattern = new
    (
        @"\A(?<weekday>Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday), "
        + @"(?<month>January|February|March|April|May|June|July|August|September|October|November|December) "
        + @"(?<day>[1-9]|[12][0-9]|3[01]), (?<year>[0-9]{4})\z"
    );



    /// <summary>
    /// Reads a calendar cell's label.
    /// </summary>
    /// <param name="text">The label, for example <c>Sunday, August 9, 2026</c>.</param>
    /// <param name="day">The day it names.</param>
    /// <returns>
    /// <see langword="false"/> when the label is not exactly that form, names a day the month does
    /// not have, or gives a weekday that is not the day's.
    /// </returns>
    public static bool TryParseCellLabel(string? text, out DateOnly day)
    {
        day = default;

        if (!CellLabelPattern.TryMatch(text, out var match))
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

        if (!DateOnly.TryParseExact(written, "MMMM d yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var read)
            || !string.Equals(read.DayOfWeek.ToString(), match.Groups["weekday"].Value, StringComparison.Ordinal))
        {
            return false;
        }

        day = read;

        return true;
    }



    /// <summary>
    /// Whether a departure airport suggestion is for the airport asked for: its text ends in that
    /// airport's code, read by <see cref="AirportText"/>.
    /// </summary>
    /// <param name="text">The suggestion's text, for example <c>PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)</c>.</param>
    /// <param name="airportCode">The code asked for.</param>
    /// <returns><see langword="true"/> when the suggestion is for that airport.</returns>
    public static bool IsSuggestionFor(string? text, string? airportCode) =>
        AirportText.TryParse(text, out _, out var code)
        && string.Equals(code, airportCode, StringComparison.Ordinal);
}
