using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Text;

/// <summary>
/// Reads an amount of money as the booking site writes it (docs/API-NOTES.md, "Text formats and
/// their traps"): <c>$</c>, then whole dollars with a comma between each group of three digits,
/// then optionally <c>.</c> and two digits of cents. Room cards show whole dollars and itinerary
/// cards show cents.
/// </summary>
/// <remarks>
/// <para>
/// The text is read exactly or not at all (DESIGN §3; Barefoot#84): anything other than one amount
/// in that form, with nothing before or after it, is not an amount. The expression is anchored,
/// runs without backtracking and gives up after a short time (<see cref="ExactPattern"/>).
/// </para>
/// <para>
/// No price on the site comes near <see cref="MaxAmount"/>, so a larger amount is taken as a
/// garbled or hostile price and refused (Barefoot#916). The expression itself allows at most five
/// digits of dollars, so the amount always fits a <see cref="decimal"/>.
/// <see cref="IsAboveMaxAmount"/> tells such an amount apart from text that is no amount at all, so
/// a reader can skip the one card instead of failing the lookup.
/// </para>
/// </remarks>
public static class MoneyText
{
    /// <summary>
    /// The largest amount read: $99,999.99. A price above it is not believed and is refused.
    /// </summary>
    public const decimal MaxAmount = 99_999.99m;



    private static readonly ExactPattern Pattern = new
    (
        @"\A\$(?<dollars>0|[1-9][0-9]{0,2}|[1-9][0-9]?,[0-9]{3})(?:\.(?<cents>[0-9]{2}))?\z"
    );

    private static readonly ExactPattern AnyAmountPattern = new
    (
        @"\A\$(?:0|[1-9][0-9]{0,2}(?:,[0-9]{3})*)(?:\.[0-9]{2})?\z"
    );



    /// <summary>
    /// Reads an amount.
    /// </summary>
    /// <param name="text">The text, for example <c>$14,044</c> or <c>$15,750.66</c>.</param>
    /// <param name="amount">The amount in US dollars.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not exactly one amount in the site's form: no
    /// <c>$</c>, a missing or misplaced comma, one or three digits of cents, a sign, spaces, or any
    /// other text around it; and when the amount is above <see cref="MaxAmount"/> (Barefoot#916).
    /// </returns>
    public static bool TryParse(string? text, out decimal amount)
    {
        amount = 0m;

        if (!Pattern.TryMatch(text, out var match))
        {
            return false;
        }

        // The pattern has already checked the form and allows at most $99,999.99, so the parse
        // only turns the digits after the "$" into a number. TryParse stays as a guard: should the
        // pattern ever be widened, an amount past decimal.MaxValue is refused instead of thrown.
        return decimal.TryParse
        (
            match.Value.AsSpan(1),
            NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,
            out amount
        );
    }



    /// <summary>
    /// Whether the text is one amount in the site's form, of any size, that is above
    /// <see cref="MaxAmount"/>: a price <see cref="TryParse"/> refuses only for its size.
    /// </summary>
    /// <param name="text">The text, for example <c>$123,456.78</c>.</param>
    /// <returns>
    /// <see langword="true"/> for an amount above <see cref="MaxAmount"/>, however many digits it
    /// has; <see langword="false"/> for an amount <see cref="TryParse"/> reads and for text that is
    /// not one amount in the site's form.
    /// </returns>
    public static bool IsAboveMaxAmount(string? text)
    {
        // An amount in the site's form has no leading zero, so one the bounded pattern refuses has
        // six or more digits of dollars: $100,000.00 or more.
        return AnyAmountPattern.TryMatch(text, out _) && !Pattern.TryMatch(text, out _);
    }
}
