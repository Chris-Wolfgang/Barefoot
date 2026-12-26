using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// An amount in the site's form above <see cref="MoneyText.MaxAmount"/> is told apart from text
/// that is no amount at all, so a reader can skip the one card (Barefoot#916).
/// </summary>
public sealed class MoneyTextAboveMaxTests
{
    [Theory]
    [InlineData("$100,000")]
    [InlineData("$100,000.00")]
    [InlineData("$123,456.78")]
    [InlineData("$999,999,999,999,999,999,999,999,999,999")]
    [InlineData("$999,999,999,999,999,999,999,999,999,999.99")]
    public void IsAboveMaxAmount_when_the_amount_is_in_the_site_form_and_above_the_cap_is_true(string text)
    {
        Assert.True(MoneyText.IsAboveMaxAmount(text));
    }



    [Theory]
    [InlineData("$99,999.99")]
    [InlineData("$0")]
    [InlineData("$14,044")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("$1,0000,000")]
    [InlineData("$0,100,000")]
    [InlineData("$100,000.0")]
    [InlineData("$100000")]
    [InlineData("-$100,000")]
    [InlineData("$100,000 per person")]
    public void IsAboveMaxAmount_when_the_amount_is_read_or_the_text_is_no_amount_is_false(string? text)
    {
        Assert.False(MoneyText.IsAboveMaxAmount(text));
    }
}
