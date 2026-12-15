using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// Money is read exactly or not at all (DESIGN §3; Barefoot#84).
/// </summary>
public sealed class MoneyTextTests
{
    [Theory]
    [InlineData("$14,044", "14044")]
    [InlineData("$15,750.66", "15750.66")]
    [InlineData("$1,706.66", "1706.66")]
    [InlineData("$999", "999")]
    [InlineData("$0", "0")]
    [InlineData("$0.50", "0.50")]
    [InlineData("$1,000,000.00", "1000000.00")]
    public void TryParse_when_the_text_is_one_amount_in_the_site_form_reads_it(string text, string expected)
    {
        Assert.True(MoneyText.TryParse(text, out var amount));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), amount);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("14,044")]
    [InlineData("$")]
    [InlineData("$14044")]
    [InlineData("$14,04")]
    [InlineData("$1,4044")]
    [InlineData("$,044")]
    [InlineData("$014")]
    [InlineData("$14,044.6")]
    [InlineData("$14,044.666")]
    [InlineData("$14,044.")]
    [InlineData("-$14,044")]
    [InlineData("$-14,044")]
    [InlineData(" $14,044")]
    [InlineData("$14,044 ")]
    [InlineData("$ 14,044")]
    [InlineData("$14,044 $15,750.66")]
    [InlineData("Room All–Inclusive Price: $14,044")]
    [InlineData("$14,044*")]
    [InlineData("US$14,044")]
    [InlineData("$１４")]
    public void TryParse_when_the_text_is_not_exactly_one_amount_refuses_it(string? text)
    {
        Assert.False(MoneyText.TryParse(text, out var amount));
        Assert.Equal(0m, amount);
    }



    [Fact]
    public void TryParse_when_the_text_is_very_long_refuses_it_without_hanging()
    {
        var text = "$1" + string.Concat(Enumerable.Repeat(",000", 50_000)) + "x";

        Assert.False(MoneyText.TryParse(text, out _));
    }



    [Fact]
    public void Timeout_when_read_is_short_and_positive()
    {
        Assert.InRange(MoneyText.Timeout, TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1));
    }
}
