using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// A leg's time of day is read exactly or not at all (DESIGN §3; Barefoot#84).
/// </summary>
public sealed class ClockTextTests
{
    [Theory]
    [InlineData("06:00 AM", 6, 0)]
    [InlineData("10:05 AM", 10, 5)]
    [InlineData("03:29 PM", 15, 29)]
    [InlineData("10:25 PM", 22, 25)]
    [InlineData("3:29PM", 15, 29)]
    [InlineData("12:05 AM", 0, 5)]
    [InlineData("12:05 PM", 12, 5)]
    [InlineData("12:00 AM", 0, 0)]
    [InlineData("11:59 PM", 23, 59)]
    public void TryParse_when_the_text_is_one_time_in_the_site_form_reads_it(string text, int hour, int minute)
    {
        Assert.True(ClockText.TryParse(text, out var time));
        Assert.Equal(new TimeOnly(hour, minute), time);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("06:00")]
    [InlineData("18:00")]
    [InlineData("00:05 AM")]
    [InlineData("13:00 PM")]
    [InlineData("6:0 AM")]
    [InlineData("06:60 AM")]
    [InlineData("06:00 am")]
    [InlineData("06:00 A.M.")]
    [InlineData("06:00  AM")]
    [InlineData(" 06:00 AM")]
    [InlineData("06:00 AM ")]
    [InlineData("06.00 AM")]
    [InlineData("006:00 AM")]
    [InlineData("06:00 AM Philadelphia Intl Arpt (PHL)")]
    public void TryParse_when_the_text_is_not_exactly_one_time_refuses_it(string? text)
    {
        Assert.False(ClockText.TryParse(text, out var time));
        Assert.Equal(default, time);
    }
}
