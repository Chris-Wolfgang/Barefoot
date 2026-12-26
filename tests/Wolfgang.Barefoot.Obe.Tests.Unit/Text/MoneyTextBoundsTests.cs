using System.Globalization;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// An amount above <see cref="MoneyText.MaxAmount"/> is taken as a garbled or hostile price and
/// refused, and an amount of 30 or more digits is refused instead of thrown (Barefoot#916).
/// </summary>
public sealed class MoneyTextBoundsTests
{
    [Theory]
    [InlineData("$99,999.99", "99999.99")]
    [InlineData("$99,999", "99999")]
    [InlineData("$10,000.00", "10000.00")]
    [InlineData("$1,000", "1000")]
    public void TryParse_when_the_amount_is_at_most_the_largest_amount_reads_it(string text, string expected)
    {
        Assert.True(MoneyText.TryParse(text, out var amount));
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
    }



    [Theory]
    [InlineData("$100,000.00")]
    [InlineData("$100,000")]
    [InlineData("$999,999.99")]
    [InlineData("$1,000,000")]
    public void TryParse_when_the_amount_is_above_the_largest_amount_refuses_it(string text)
    {
        Assert.False(MoneyText.TryParse(text, out var amount));
        Assert.Equal(0m, amount);
    }



    [Theory]
    [InlineData("$999,999,999,999,999,999,999,999,999,999")]
    [InlineData("$999,999,999,999,999,999,999,999,999,999.99")]
    [InlineData("$100,000,000,000,000,000,000,000,000,000,000,000,000,000,000")]
    public void TryParse_when_the_amount_has_30_or_more_digits_refuses_it_without_throwing(string text)
    {
        Assert.False(MoneyText.TryParse(text, out var amount));
        Assert.Equal(0m, amount);
    }



    [Fact]
    public void MaxAmount_when_read_is_99_999_dollars_and_99_cents()
    {
        Assert.Equal(99_999.99m, MoneyText.MaxAmount);
    }
}
