using System.Globalization;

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
/// runs without backtracking and gives up after a short time (<see cref="ExactPattern"/>).
/// </remarks>
public static class MoneyText
{
    private static readonly ExactPattern Pattern = new
    (
        @"\A\$(?<dollars>0|[1-9][0-9]{0,2}(?:,[0-9]{3})*)(?:\.(?<cents>[0-9]{2}))?\z"
    );



    /// <summary>
    /// Reads an amount.
    /// </summary>
    /// <param name="text">The text, for example <c>$14,044</c> or <c>$15,750.66</c>.</param>
    /// <param name="amount">The amount in US dollars.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly one amount in the site's form: no
    /// <c>$</c>, a missing or misplaced comma, one or three digits of cents, a sign, spaces, or any
    /// other text around it; and when the amount is too large for a <see cref="decimal"/>
    /// (Barefoot#916).
    /// </returns>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0m;

        if (!Pattern.TryMatch(text, out var match))
        {
            return false;
        }

        // The pattern has already checked the form, so the parse only turns the digits after the
        // "$" into a number. It reads dollars and cents together, so neither part nor their sum can
        // overflow: an amount past decimal.MaxValue is refused instead of thrown.
        return decimal.TryParse
        (
            match.Value.AsSpan(1),
            NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out amount
        );
    }
}
