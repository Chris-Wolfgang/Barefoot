using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads an amount of money as the booking site writes it (docs/API-NOTES.md, "Text formats and
/// their traps"): <c>$</c>, then whole dollars with a comma between each group of three digits,
/// then optionally <c>.</c> and two digits of cents. Room cards show whole dollars and itinerary
/// cards show cents.
/// </summary>
/// <remarks>
/// The text is read exactly or not at all (DESIGN §3; Barefoot#84): anything other than one amount
/// in that form, with nothing before or after it, is not an amount. The expression is anchored,
/// runs without backtracking and gives up after <see cref="Timeout"/>.
/// </remarks>
public static class MoneyText
{
    /// <summary>
    /// How long one match may take. Text from a page is short; a match that takes longer is not a
    /// price.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(100);

    private static readonly Regex Pattern = new
    (
        @"\A\$(?<dollars>0|[1-9][0-9]{0,2}(?:,[0-9]{3})*)(?:\.(?<cents>[0-9]{2}))?\z",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking | RegexOptions.ExplicitCapture,
        Timeout
    );



    /// <summary>
    /// Reads an amount.
    /// </summary>
    /// <param name="text">The text, for example <c>$14,044</c> or <c>$15,750.66</c>.</param>
    /// <param name="amount">The amount in US dollars.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly one amount in the site's form: no
    /// <c>$</c>, a missing or misplaced comma, one or three digits of cents, a sign, spaces, or any
    /// other text around it.
    /// </returns>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0m;

        if (text is null || !TryMatch(text, out var match))
        {
            return false;
        }

        var dollars = decimal.Parse
        (
            match.Groups["dollars"].Value,
            NumberStyles.AllowThousands,
            CultureInfo.InvariantCulture
        );
        var cents = match.Groups["cents"] is { Success: true } group
            ? decimal.Parse(group.Value, NumberStyles.None, CultureInfo.InvariantCulture) / 100m
            : 0m;

        amount = dollars + cents;

        return true;
    }



    /// <summary>
    /// Matches the text, and treats a match that runs out of time as no match.
    /// </summary>
    private static bool TryMatch(string text, [NotNullWhen(true)] out Match? match)
    {
        try
        {
            match = Pattern.Match(text);
        }
        catch (RegexMatchTimeoutException)
        {
            match = null;
            return false;
        }

        if (!match.Success)
        {
            match = null;
            return false;
        }

        return true;
    }
}
