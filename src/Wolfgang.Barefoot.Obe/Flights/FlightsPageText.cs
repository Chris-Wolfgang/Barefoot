using System.Globalization;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Flights;

/// <summary>
/// Reads the two lines above the itinerary cards on the Flights step (docs/API-NOTES.md,
/// "Itinerary cards"): the heading <c>&lt;ORIGIN CITY&gt; (XXX) - &lt;GATEWAY NAME&gt; (YYY)</c>
/// and the count <c>N ROUNDTRIPS MATCHING YOUR PREFERENCES</c>.
/// </summary>
/// <remarks>
/// They let a lookup check that the page is for the airports it asked about and that it read every
/// card the page says it has, so a page for another route, or a list cut short, is an error rather
/// than results (DESIGN §3; Barefoot#85).
/// </remarks>
public static class FlightsPageText
{
    private const string Separator = ") - ";

    private static readonly ExactPattern CountPattern = new
    (
        @"\A(?:(?<one>1) ROUNDTRIP|(?<many>0|[2-9]|[1-9][0-9]+) ROUNDTRIPS) MATCHING YOUR PREFERENCES\z"
    );



    /// <summary>
    /// Reads the heading.
    /// </summary>
    /// <param name="text">The text, for example <c>PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)</c>.</param>
    /// <param name="departureCode">The departure airport's code, for example <c>PHL</c>.</param>
    /// <param name="gatewayCode">The gateway airport's code, for example <c>UVF</c>.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly two airports joined by <c> - </c>, or
    /// could be split into two airports in more than one way.
    /// </returns>
    public static bool TryParseHeading(string? text, out string departureCode, out string gatewayCode)
    {
        departureCode = string.Empty;
        gatewayCode = string.Empty;

        if (text is null)
        {
            return false;
        }

        // The separator starts with the departure airport's closing parenthesis, which the split takes away.
        var parts = text.Split(Separator);

        if (parts.Length != 2)
        {
            return false;
        }

        if (!AirportText.TryParse(parts[0] + ")", out _, out var from)
            || !AirportText.TryParse(parts[1], out _, out var to))
        {
            return false;
        }

        departureCode = from;
        gatewayCode = to;

        return true;
    }



    /// <summary>
    /// Reads how many round trips the page says it lists.
    /// </summary>
    /// <param name="text">The text, for example <c>50 ROUNDTRIPS MATCHING YOUR PREFERENCES</c>.</param>
    /// <param name="count">How many round trips, 0 or more.</param>
    /// <returns><see langword="false"/> when the text is not exactly that count in that form.</returns>
    public static bool TryParseCount(string? text, out int count)
    {
        count = 0;

        if (!CountPattern.TryMatch(text, out var match))
        {
            return false;
        }

        var digits = match.Groups["one"] is { Success: true } one ? one.Value : match.Groups["many"].Value;

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out count);
    }
}
