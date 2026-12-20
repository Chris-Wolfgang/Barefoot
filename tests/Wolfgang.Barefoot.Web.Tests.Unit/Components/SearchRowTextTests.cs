using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SearchRowText"/>: the words of a row of the searches list.
/// </summary>
public sealed class SearchRowTextTests
{
    [Fact]
    public void Window_when_recurring_names_the_months_and_days_every_year()
    {
        var definition = Definition(WindowKind.Recurring) with
        {
            RecurringFirstMonth = 3,
            RecurringFirstDay = 1,
            RecurringLastMonth = 4,
            RecurringLastDay = 15,
        };

        Assert.Equal("Mar 1 \u2013 Apr 15, every year", SearchRowText.Window(definition));
    }



    [Fact]
    public void Window_when_one_time_names_the_dates()
    {
        var definition = Definition(WindowKind.OneTime) with
        {
            FirstCheckIn = new DateOnly(2027, 3, 1),
            LastCheckIn = new DateOnly(2027, 3, 9),
        };

        Assert.Equal("1 Mar 2027 \u2013 9 Mar 2027", SearchRowText.Window(definition));
    }



    [Fact]
    public void Window_when_fields_are_missing_marks_each_unknown_end()
    {
        Assert.Equal("? \u2013 ?, every year", SearchRowText.Window(Definition(WindowKind.Recurring) with { RecurringLastDay = 4 }));
        Assert.Equal("? \u2013 ?, every year", SearchRowText.Window(Definition(WindowKind.Recurring) with { RecurringLastMonth = 4 }));
        Assert.Equal("? \u2013 ?", SearchRowText.Window(Definition(WindowKind.OneTime)));
    }



    [Fact]
    public void Window_when_the_kind_is_not_set_shows_nothing()
    {
        Assert.Equal(SearchRowText.None, SearchRowText.Window(Definition(WindowKind.NotSet)));
    }



    [Fact]
    public void LastRun_when_the_search_never_ran_shows_nothing()
    {
        Assert.Equal(SearchRowText.None, SearchRowText.LastRun(null));
    }



    [Fact]
    public void LastRun_when_a_run_is_in_progress_says_so_in_words()
    {
        var run = new SearchLastRunResponse(null, new DateTimeOffset(2026, 12, 1, 23, 59, 0, TimeSpan.Zero), RecentResultStatus.InProgress, null, null);

        Assert.Equal("1 Dec 2026 \u00b7 In progress", SearchRowText.LastRun(run));
    }



    [Theory]
    [InlineData(RecentResultStatus.Complete, "Complete")]
    [InlineData(RecentResultStatus.Failed, "Failed")]
    [InlineData(RecentResultStatus.InProgress, "In progress")]
    public void Outcome_when_named_reads_as_the_ui_vocabulary(RecentResultStatus status, string expected)
    {
        Assert.Equal(expected, SearchRowText.Outcome(status));
    }



    [Theory]
    [InlineData(null, "\u2014")]
    [InlineData("0", "$0")]
    [InlineData("1234.4", "$1,234")]
    [InlineData("-120", "-$120")]
    public void Money_when_formatted_is_whole_dollars(string? amount, string expected)
    {
        Assert.Equal(expected, SearchRowText.Money(Parse(amount)));
    }



    [Theory]
    [InlineData(null, "\u2014")]
    [InlineData("0", "$0")]
    [InlineData("40", "+$40")]
    [InlineData("-40", "-$40")]
    public void Change_when_formatted_is_signed(string? amount, string expected)
    {
        Assert.Equal(expected, SearchRowText.Change(Parse(amount)));
    }



    [Fact]
    public void Showing_when_a_later_page_counts_from_one()
    {
        var page = new Page<int>([1, 2, 3], NextCursor: null, PreviousCursor: "p", FirstItemIndex: 25, TotalCount: 28);

        Assert.Equal("Showing 26\u201328 of 28", SearchRowText.Showing(page));
    }



    private static decimal? Parse(string? amount)
    {
        return amount is null
            ? null
            : decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture);
    }



    private static SearchDefinition Definition(WindowKind kind)
    {
        return new SearchDefinition
        {
            Name = "A search",
            Brand = Brand.Sandals,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = kind,
        };
    }
}
