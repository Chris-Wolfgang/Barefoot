using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// An amount in the site's form that is too large for <see cref="decimal"/> is refused, not thrown
/// (Barefoot#916).
/// </summary>
public sealed class MoneyTextOverflowTests
{
    [Theory]
    [InlineData("$999,999,999,999,999,999,999,999,999,999")]
    [InlineData("$79,228,162,514,264,337,593,543,950,336")]
    [InlineData("$79,228,162,514,264,337,593,543,950,335.99")]
    [InlineData("$1,000,000,000,000,000,000,000,000,000,000,000,000.00")]
    public void TryParse_when_the_amount_is_too_large_for_a_decimal_refuses_it(string text)
    {
        Assert.False(MoneyText.TryParse(text, out var amount));
        Assert.Equal(0m, amount);
    }
}
