using System.Globalization;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

public sealed class WindowMessageCultureTests
{
    private const string ExpectedMessage = "The last check-in date 2027-06-13 is before the first, 2027-06-14.";



    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    public void OneTimeWindow_when_the_current_culture_uses_another_calendar_still_shows_ISO_dates(string culture)
    {
        var exception = UnderCulture
        (
            culture,
            () => Assert.Throws<ArgumentException>
            (
                () => new OneTimeWindow(new DateOnly(2027, 6, 14), new DateOnly(2027, 6, 13))
            )
        );

        Assert.StartsWith(ExpectedMessage, exception.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    public void ResolvedWindow_when_the_current_culture_uses_another_calendar_still_shows_ISO_dates(string culture)
    {
        var exception = UnderCulture
        (
            culture,
            () => Assert.Throws<ArgumentException>
            (
                () => new ResolvedWindow(new DateOnly(2027, 6, 14), new DateOnly(2027, 6, 13))
            )
        );

        Assert.StartsWith(ExpectedMessage, exception.Message, StringComparison.Ordinal);
    }



    private static ArgumentException UnderCulture(string culture, Func<ArgumentException> act)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            return act();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
