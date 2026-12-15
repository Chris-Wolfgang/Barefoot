using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Text;

/// <summary>
/// A leg's date is read exactly, and its weekday has to agree with it (DESIGN §3; Barefoot#84).
/// </summary>
public sealed class FlightDateTextTests
{
    [Theory]
    [InlineData("Sunday, Aug 09, 2026", 2026, 8, 9, false)]
    [InlineData("Sunday, Aug 16, 2026", 2026, 8, 16, false)]
    [InlineData("Sunday, Aug 16, 2026 - Overnight Flight", 2026, 8, 16, true)]
    [InlineData("Friday, Jan 01, 2027", 2027, 1, 1, false)]
    [InlineData("Tuesday, Feb 29, 2028", 2028, 2, 29, false)]
    [InlineData("Thursday, Dec 31, 2026", 2026, 12, 31, false)]
    public void TryParse_when_the_text_is_one_date_in_the_site_form_reads_it(string text, int year, int month, int day, bool overnight)
    {
        Assert.True(FlightDateText.TryParse(text, out var date, out var readOvernight));
        Assert.Equal(new DateOnly(year, month, day), date);
        Assert.Equal(overnight, readOvernight);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Saturday, Aug 09, 2026")]
    [InlineData("Sun, Aug 09, 2026")]
    [InlineData("Sunday, August 09, 2026")]
    [InlineData("Sunday, aug 09, 2026")]
    [InlineData("Sunday, Aug 9, 2026")]
    [InlineData("Sunday Aug 09 2026")]
    [InlineData("Monday, Feb 29, 2027")]
    [InlineData("Tuesday, Feb 30, 2027")]
    [InlineData("Sunday, Aug 00, 2026")]
    [InlineData("Sunday, Aug 09, 26")]
    [InlineData("Sunday, Aug 09, 2026 - Overnight")]
    [InlineData("Sunday, Aug 09, 2026 -Overnight Flight")]
    [InlineData("Sunday, Aug 09, 2026 ")]
    [InlineData("Sunday, Aug 09, 2026\nStandard Economy (Q)")]
    public void TryParse_when_the_text_is_not_exactly_one_consistent_date_refuses_it(string? text)
    {
        Assert.False(FlightDateText.TryParse(text, out var date, out var overnight));
        Assert.Equal(default, date);
        Assert.False(overnight);
    }
}
