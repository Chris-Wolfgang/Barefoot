using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SearchRowText"/>: the words and the classes of the columns the locked list adds: the
/// stay, the two lines of the window, whether it passed, and the colours (DESIGN §12).
/// </summary>
public sealed class SearchRowColumnsTextTests
{
    [Theory]
    [InlineData(7, 2, 0, 0, true, "7 nights \u00b7 2 adults \u00b7 flights")]
    [InlineData(1, 1, 0, 0, false, "1 night \u00b7 1 adult")]
    [InlineData(5, 2, 1, 1, false, "5 nights \u00b7 2 adults \u00b7 1 child \u00b7 1 infant")]
    [InlineData(5, 2, 2, 3, true, "5 nights \u00b7 2 adults \u00b7 2 children \u00b7 3 infants \u00b7 flights")]
    public void Stay_when_written_counts_the_nights_and_the_party_and_names_flights
    (
        int nights,
        int adults,
        int children,
        int infants,
        bool flights,
        string expected
    )
    {
        var definition = Definition(WindowKind.Recurring) with
        {
            NightCount = nights,
            AdultCount = adults,
            ChildCount = children,
            InfantCount = infants,
            IncludeFlights = flights,
        };

        Assert.Equal(expected, SearchRowText.Stay(definition));
    }



    [Fact]
    public void WindowEnds_when_the_window_is_recurring_or_one_time_gives_each_end()
    {
        var recurring = Definition(WindowKind.Recurring) with
        {
            RecurringFirstMonth = 2,
            RecurringFirstDay = 15,
            RecurringLastMonth = 3,
            RecurringLastDay = 16,
        };

        Assert.Equal(("Feb 15", "Mar 16"), SearchRowText.WindowEnds(recurring));
        Assert.Equal(("3 Oct 2026", "17 Oct 2026"), SearchRowText.WindowEnds(OneTime()));
        Assert.Null(SearchRowText.WindowEnds(Definition(WindowKind.NotSet)));
    }



    [Fact]
    public void HasPassed_when_the_last_check_in_is_today_in_UTC_is_false_until_the_day_ends()
    {
        var lastMoment = TestClock.AtUtc(2026, 10, 17, 23, 59).GetUtcNow();
        var nextDay = TestClock.AtUtc(2026, 10, 18).GetUtcNow();

        Assert.False(SearchRowText.HasPassed(OneTime(), lastMoment));
        Assert.True(SearchRowText.HasPassed(OneTime(), nextDay));
        Assert.True(SearchRowText.HasPassed(OneTime(), nextDay.ToOffset(TimeSpan.FromHours(-5))));
    }



    [Fact]
    public void HasPassed_when_the_window_is_recurring_or_has_no_last_day_is_false()
    {
        var now = TestClock.AtUtc(2030, 1, 1).GetUtcNow();

        Assert.False(SearchRowText.HasPassed(OneTime() with { WindowKind = WindowKind.Recurring }, now));
        Assert.False(SearchRowText.HasPassed(Definition(WindowKind.OneTime), now));
    }



    [Theory]
    [InlineData(RecentResultStatus.Complete, "searches-ok")]
    [InlineData(RecentResultStatus.Incomplete, "searches-warning")]
    [InlineData(RecentResultStatus.Failed, "searches-bad")]
    [InlineData(RecentResultStatus.InProgress, "searches-neutral")]
    [InlineData(RecentResultStatus.Skipped, "searches-neutral")]
    public void OutcomeClass_when_given_an_outcome_gives_its_colour(RecentResultStatus status, string expected)
    {
        Assert.Equal(expected, SearchRowText.OutcomeClass(status));
    }



    [Theory]
    [InlineData(SearchStatus.Active, "searches-ok")]
    [InlineData(SearchStatus.Draft, "searches-neutral")]
    [InlineData(SearchStatus.Inactive, "searches-neutral")]
    public void StatusClass_when_given_a_status_colours_only_an_active_one(SearchStatus status, string expected)
    {
        Assert.Equal(expected, SearchRowText.StatusClass(status));
    }



    [Theory]
    [InlineData(-1, "searches-cheaper")]
    [InlineData(0, "searches-unchanged")]
    [InlineData(1, "searches-dearer")]
    [InlineData(null, "searches-unchanged")]
    public void ChangeClass_when_given_a_change_says_which_way_it_went(int? amount, string expected)
    {
        Assert.Equal(expected, SearchRowText.ChangeClass(amount));
    }



    private static SearchDefinition OneTime()
    {
        return Definition(WindowKind.OneTime) with
        {
            FirstCheckIn = new DateOnly(2026, 10, 3),
            LastCheckIn = new DateOnly(2026, 10, 17),
        };
    }



    private static SearchDefinition Definition(WindowKind kind)
    {
        return new SearchDefinition { Name = "A search", Brand = Brand.Beaches, NightCount = 7, AdultCount = 2, WindowKind = kind };
    }
}
