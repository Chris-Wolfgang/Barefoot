using System.Globalization;
using CsCheck;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Tests.Fuzz;

/// <summary>
/// A price on the booking site is read exactly or not at all (Barefoot#84): every amount the site
/// writes reads back as itself, and no text, however odd, makes the reader throw or read an amount
/// that the text does not show.
/// </summary>
public sealed class MoneyTextFuzzTests
{
    private static readonly Gen<string> Written = Gen.OneOf
    (
        Gen.Long[0, 999_999_999_999].Select(dollars => "$" + dollars.ToString("#,##0", CultureInfo.InvariantCulture)),
        Gen.Long[0, 99_999_999_999_999].Select(cents => "$" + (cents / 100m).ToString("#,##0.00", CultureInfo.InvariantCulture))
    );

    private static readonly Gen<string> AnyText = Gen.OneOf
    (
        Gen.String[0, 24],
        Gen.String[Gen.Char["$0123456789,. -+"], 0, 24],
        Gen.String[Gen.Char["0123456789,."], 25, 64].Select(digits => "$" + digits),
        Gen.Select(Gen.Int[1, 999], Gen.Int[10, 15], (lead, groups) => "$" + lead.ToString(CultureInfo.InvariantCulture) + string.Concat(Enumerable.Repeat(",999", groups))),
        Written,
        Gen.Select(Written, Gen.Int[0, 40], (text, at) => text.Remove(at % text.Length, 1)),
        Gen.Select(Written, Gen.Int[0, 40], Gen.Char["$0123456789,. -+"], (text, at, added) => text.Insert(at % (text.Length + 1), added.ToString()))
    );



    [Fact]
    public void TryParse_when_given_whole_dollars_as_the_site_writes_them_reads_them_back()
    {
        Gen
            .Long[0, 999_999_999_999]
            .Sample
            (
                dollars => AssertReadsBack("$" + dollars.ToString("#,##0", CultureInfo.InvariantCulture), dollars),
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParse_when_given_dollars_and_cents_as_the_site_writes_them_reads_them_back()
    {
        Gen
            .Long[0, 99_999_999_999_999]
            .Select(cents => cents / 100m)
            .Sample
            (
                amount => AssertReadsBack("$" + amount.ToString("#,##0.00", CultureInfo.InvariantCulture), amount),
                iter: FuzzRun.Iterations
            );
    }



    [Fact]
    public void TryParse_when_given_any_text_reads_only_what_the_site_would_write()
    {
        AnyText.Sample
        (
            text =>
            {
                if (!MoneyText.TryParse(text, out var amount))
                {
                    return;
                }

                var written = amount.ToString(text.Contains('.', StringComparison.Ordinal) ? "#,##0.00" : "#,##0", CultureInfo.InvariantCulture);

                Assert.Equal("$" + written, text);
            },
            iter: FuzzRun.Iterations
        );
    }



    private static void AssertReadsBack(string text, decimal expected)
    {
        Assert.True(MoneyText.TryParse(text, out var amount), text);
        Assert.Equal(expected, amount);
    }
}
