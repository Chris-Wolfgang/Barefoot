using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads a time of day as a flight leg writes it (docs/API-NOTES.md, "Text formats and their
/// traps"): the hour on a twelve-hour clock, <c>:</c>, two digits of minutes, then <c>AM</c> or
/// <c>PM</c>, with or without a space before it. <c>12:05 AM</c> is five past midnight and
/// <c>12:05 PM</c> five past noon.
/// </summary>
/// <remarks>
/// The time is local to the airport it is shown with; this reads only the clock. Anything else is
/// not a time (DESIGN §3; Barefoot#84).
/// </remarks>
public static class ClockText
{
    private static readonly ExactPattern Pattern = new
    (
        @"\A(?<hour>0?[1-9]|1[0-2]):(?<minute>[0-5][0-9]) ?(?<half>AM|PM)\z"
    );



    /// <summary>
    /// Reads a time of day.
    /// </summary>
    /// <param name="text">The text, for example <c>06:00 AM</c>, <c>10:25 PM</c> or <c>3:29PM</c>.</param>
    /// <param name="time">The time of day.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly one time in that form: an hour of 0 or
    /// above 12, minutes not two digits or above 59, a lower-case or missing <c>AM</c>/<c>PM</c>,
    /// more than one space, or any other text around it.
    /// </returns>
    public static bool TryParse(string? text, out TimeOnly time)
    {
        time = default;

        if (!Pattern.TryMatch(text, out var match))
        {
            return false;
        }

        var hour = int.Parse(match.Groups["hour"].Value, NumberStyles.None, CultureInfo.InvariantCulture) % 12;
        var minute = int.Parse(match.Groups["minute"].Value, NumberStyles.None, CultureInfo.InvariantCulture);

        if (string.Equals(match.Groups["half"].Value, "PM", StringComparison.Ordinal))
        {
            hour += 12;
        }

        time = new TimeOnly(hour, minute);

        return true;
    }
}
