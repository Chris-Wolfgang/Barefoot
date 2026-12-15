using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads the short counts the booking site shows (docs/API-NOTES.md): how many rooms are left on a
/// room card, and how many stops a direction of a flight makes. The noun agrees with the number:
/// <c>1 ROOM LEFT</c> and <c>4 ROOMS LEFT</c>, <c>1 Stop</c> and <c>2 Stops</c>.
/// </summary>
/// <remarks>
/// Only <c>N ROOMS LEFT</c> and <c>1 Stop</c> were captured; the singular and plural partners are
/// the forms English gives them. A count in any other form is an error for that item (DESIGN §3;
/// Barefoot#84).
/// </remarks>
public static class CountText
{
    private static readonly ExactPattern RoomsLeftPattern = new
    (
        @"\A(?:(?<one>1) ROOM|(?<many>[2-9]|[1-9][0-9]+) ROOMS) LEFT\z"
    );

    private static readonly ExactPattern StopsPattern = new
    (
        @"\A(?:(?<one>1) Stop|(?<many>[02-9]|[1-9][0-9]+) Stops)\z"
    );



    /// <summary>
    /// Reads how many rooms are left.
    /// </summary>
    /// <param name="text">The text, for example <c>4 ROOMS LEFT</c>.</param>
    /// <param name="count">How many rooms are left, at least 1.</param>
    /// <returns><see langword="false"/> when the text is not exactly that count in that form.</returns>
    public static bool TryParseRoomsLeft(string? text, out int count) => TryRead(RoomsLeftPattern, text, out count);



    /// <summary>
    /// Reads how many stops a direction makes.
    /// </summary>
    /// <param name="text">The text, for example <c>1 Stop</c> or <c>0 Stops</c>.</param>
    /// <param name="count">How many stops, 0 or more.</param>
    /// <returns><see langword="false"/> when the text is not exactly that count in that form.</returns>
    public static bool TryParseStops(string? text, out int count) => TryRead(StopsPattern, text, out count);



    private static bool TryRead(ExactPattern pattern, string? text, out int count)
    {
        count = 0;

        if (!pattern.TryMatch(text, out var match))
        {
            return false;
        }

        var digits = match.Groups["one"] is { Success: true } one ? one.Value : match.Groups["many"].Value;

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out count);
    }
}
