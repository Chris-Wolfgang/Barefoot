namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads an airport as the booking site writes it (docs/API-NOTES.md, "Text formats and their
/// traps"): its name, a space, then its three-letter code in parentheses at the very end, for
/// example <c>Philadelphia Intl Arpt (PHL)</c>.
/// </summary>
/// <remarks>
/// Only the last parentheses are the code, and only when they hold exactly three capital letters:
/// a city or state can also appear in parentheses, such as <c>STATE(ST)</c>, and that is part of
/// the name, never a code (DESIGN §3; Barefoot#84).
/// </remarks>
public static class AirportText
{
    private static readonly ExactPattern Pattern = new
    (
        @"\A(?<name>[^\s](?:.*[^\s])?) \((?<code>[A-Z]{3})\)\z"
    );



    /// <summary>
    /// Reads an airport.
    /// </summary>
    /// <param name="text">The text, for example <c>Hewanorra Intl (UVF)</c>.</param>
    /// <param name="name">The airport's name as shown, for example <c>Hewanorra Intl</c>.</param>
    /// <param name="code">The airport's three-letter code, for example <c>UVF</c>.</param>
    /// <returns>
    /// <see langword="false"/> when the text does not end in a space and three capital letters in
    /// parentheses, or has no name before them.
    /// </returns>
    public static bool TryParse(string? text, out string name, out string code)
    {
        name = string.Empty;
        code = string.Empty;

        if (!Pattern.TryMatch(text, out var match))
        {
            return false;
        }

        name = match.Groups["name"].Value;
        code = match.Groups["code"].Value;

        return true;
    }
}
