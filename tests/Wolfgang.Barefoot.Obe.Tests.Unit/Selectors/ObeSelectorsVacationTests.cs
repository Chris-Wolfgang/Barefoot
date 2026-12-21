using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Selectors;

public sealed class ObeSelectorsVacationTests
{
    [Fact]
    public void ResortOption_when_given_a_resort_code_names_its_option()
    {
        Assert.Equal("select[name='rstCode'] option[value='SLU']", ObeSelectors.ResortOption("SLU"));
    }



    [Theory]
    [InlineData("slu")]
    [InlineData("SL']")]
    public void ResortOption_when_given_what_is_not_a_resort_code_throws(string code)
    {
        Assert.Throws<ArgumentException>(() => ObeSelectors.ResortOption(code));
    }



    [Fact]
    public void VisibleCalendarCell_when_given_a_day_keeps_only_the_shown_cell()
    {
        Assert.Equal
        (
            "div[role=button][data-testid='calendar-cell-ui'][data-date='2026-08-09'] >> visible=true",
            ObeSelectors.VisibleCalendarCell(new DateOnly(2026, 8, 9))
        );
    }



    [Fact]
    public void VacationPage_when_read_is_the_room_path_over_https()
    {
        Assert.Equal(Uri.UriSchemeHttps, ObeSelectors.VacationPage.Scheme);
        Assert.Equal("/room/", ObeSelectors.VacationPage.AbsolutePath);
    }
}
