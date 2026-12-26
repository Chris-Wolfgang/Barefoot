using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// A check-in date is at most <see cref="SearchValidator.MaxYearsAhead"/> years after today
/// (Barefoot#896): a window further out is refused when the search is saved, with a clear error,
/// instead of a search that expands to nothing.
/// </summary>
public sealed class SearchValidatorYearsAheadTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);

    private static readonly Guid Resort = Guid.Parse("11111111-1111-1111-1111-111111111111");



    [Fact]
    public void MaxYearsAhead_when_read_is_two_years()
    {
        Assert.Equal(2, SearchValidator.MaxYearsAhead);
    }



    [Fact]
    public void Validate_when_the_last_check_in_is_one_day_more_than_two_years_ahead_refuses_it_on_the_last_date()
    {
        var failure = Assert.Single
        (
            SearchValidator.Validate(OneTime(new DateOnly(2028, 12, 20), new DateOnly(2028, 12, 27)), Today)
        );

        Assert.Same(SearchErrors.WindowTooFarAhead, failure.Code);
        Assert.Equal("LastCheckIn", failure.Field);
        Assert.Equal
        (
            "A check-in date is at most 2 years ahead; the last one, 2028-12-27, is after 2028-12-26.",
            failure.Message
        );
    }



    [Fact]
    public void Validate_when_the_last_check_in_is_exactly_two_years_ahead_accepts_it()
    {
        Assert.Empty(SearchValidator.Validate(OneTime(new DateOnly(2028, 12, 20), new DateOnly(2028, 12, 26)), Today));
    }



    [Fact]
    public void Validate_when_the_window_ends_on_the_last_day_of_the_calendar_refuses_it()
    {
        var failure = Assert.Single
        (
            SearchValidator.Validate(OneTime(new DateOnly(9999, 12, 25), DateOnly.MaxValue), Today)
        );

        Assert.Same(SearchErrors.WindowTooFarAhead, failure.Code);
        Assert.Equal("LastCheckIn", failure.Field);
    }



    [Fact]
    public void Validate_when_today_is_29_February_counts_two_years_to_28_February()
    {
        var leapDay = new DateOnly(2028, 2, 29);

        Assert.Empty(SearchValidator.Validate(OneTime(new DateOnly(2030, 2, 1), new DateOnly(2030, 2, 28)), leapDay));
        Assert.Same
        (
            SearchErrors.WindowTooFarAhead,
            Assert.Single(SearchValidator.Validate(OneTime(new DateOnly(2030, 2, 1), new DateOnly(2030, 3, 1)), leapDay)).Code
        );
    }



    [Fact]
    public void Validate_when_the_dates_are_reversed_far_ahead_reports_only_that_they_are_reversed()
    {
        var failure = Assert.Single
        (
            SearchValidator.Validate(OneTime(new DateOnly(9999, 12, 31), new DateOnly(9999, 12, 30)), Today)
        );

        Assert.Same(SearchErrors.WindowDatesReversed, failure.Code);
    }



    [Fact]
    public void Validate_when_a_recurring_window_is_checked_years_before_it_is_never_too_far_ahead()
    {
        var recurring = OneTime(first: null, last: null) with
        {
            WindowKind = WindowKind.Recurring,
            RecurringFirstMonth = 12,
            RecurringFirstDay = 1,
            RecurringLastMonth = 12,
            RecurringLastDay = 31,
        };

        Assert.Empty(SearchValidator.Validate(recurring, Today));
    }



    [Fact]
    public void BuildWindow_when_the_window_is_far_ahead_builds_it_as_entered()
    {
        var window = Assert.IsType<OneTimeWindow>
        (
            SearchValidator.BuildWindow(OneTime(new DateOnly(9999, 12, 25), DateOnly.MaxValue))
        );

        Assert.Equal(DateOnly.MaxValue, window.Last);
    }



    [Fact]
    public void RefusalsOf_when_a_Draft_is_far_ahead_refuses_it_as_a_wrong_value()
    {
        var farAhead = OneTime(new DateOnly(2030, 1, 1), new DateOnly(2030, 1, 7));

        Assert.Equal
        (
            [SearchErrors.WindowTooFarAhead],
            SearchCompleteness.RefusalsOf(farAhead, SearchStatus.Draft, Today).Select(failure => failure.Code)
        );
        Assert.Empty(SearchCompleteness.LeftOutOf(farAhead));
    }



    private static SearchDefinition OneTime(DateOnly? first, DateOnly? last)
    {
        return new SearchDefinition
        {
            Name = "Far away",
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = first,
            LastCheckIn = last,
        };
    }
}
