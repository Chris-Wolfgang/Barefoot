using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary><see cref="ResultText"/>: the words of the Results page.</summary>
public sealed class ResultTextTests
{
    private static readonly Guid Id = Guid.Parse("95000000-0000-4000-8000-000000000001");

    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");



    [Fact]
    public void Address_when_a_run_is_named_carries_it_as_a_digest_link_does()
    {
        Assert.Equal($"searches/{Id}/results", ResultText.Address(Id, searchRunId: null));
        Assert.Equal($"searches/{Id}/results?run={Guid.Empty}", ResultText.Address(Id, Guid.Empty));
    }



    [Theory]
    [InlineData(SearchStatus.Active, "Spring")]
    [InlineData(SearchStatus.Inactive, "Spring (inactive)")]
    [InlineData(SearchStatus.Draft, "Spring (draft)")]
    public void Search_when_not_active_says_its_status(SearchStatus status, string expected)
    {
        var definition = new SearchDefinition { Name = "Spring", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };

        Assert.Equal(expected, ResultText.Search(new SearchResponse(Id, Id, status, 1, definition)));
    }



    [Fact]
    public void Picker_when_nothing_is_chosen_has_no_text()
    {
        Assert.Equal("", ResultText.Search(search: null));
        Assert.Equal("", ResultText.Run(run: null, NewYork, isLatest: true));
    }



    [Theory]
    [InlineData(RunStatus.Complete, true, "Tue 3 Nov 2026, 23:30 \u00b7 Complete \u00b7 latest")]
    [InlineData(RunStatus.InProgress, true, "Tue 3 Nov 2026, 23:30 \u00b7 In progress \u00b7 latest")]
    [InlineData(RunStatus.Incomplete, false, "Tue 3 Nov 2026, 23:30 \u00b7 Incomplete")]
    [InlineData(RunStatus.Failed, false, "Tue 3 Nov 2026, 23:30 \u00b7 Failed")]
    public void Run_when_shown_gives_its_capture_in_the_viewers_zone_and_its_outcome(RunStatus outcome, bool isLatest, string expected)
    {
        var run = new ResultRunResponse(Id, new DateTimeOffset(2026, 11, 4, 4, 30, 0, TimeSpan.Zero), outcome);

        Assert.Equal(expected, ResultText.Run(run, NewYork, isLatest));
    }



    [Theory]
    [InlineData("totalAmount", "Cheapest total")]
    [InlineData("roomAmount", "Room price")]
    [InlineData("checkIn", "Check-in date")]
    [InlineData("resortName", "Resort")]
    public void Sort_when_the_api_offers_it_has_a_name(string sort, string expected)
    {
        Assert.Contains(sort, ResultText.Sorts);
        Assert.Equal(expected, ResultText.Sort(sort));
    }



    [Theory]
    [InlineData(7, "Wed 24 Feb 2027 \u00b7 7 nights")]
    [InlineData(1, "Wed 24 Feb 2027 \u00b7 1 night")]
    public void Stay_when_shown_gives_the_check_in_and_the_nights(int nights, string expected)
    {
        Assert.Equal(expected, ResultText.Stay(Option(level: null, view: null, nights)));
    }



    [Theory]
    [InlineData("Club", "Beachfront", "Club \u00b7 Beachfront")]
    [InlineData("Club", null, "Club")]
    [InlineData(null, "Beachfront", "Beachfront")]
    [InlineData(null, null, "")]
    public void LevelAndView_when_one_was_not_read_leaves_it_out(string? level, string? view, string expected)
    {
        Assert.Equal(expected, ResultText.LevelAndView(Option(level, view, nights: 7)));
    }



    [Theory]
    [InlineData(612, 1048, 36, "$612 \u2013 $1,048 \u00b7 36 options")]
    [InlineData(612, 612, 1, "$612 \u00b7 1 option")]
    public void Fares_when_there_is_one_fare_give_no_range(int cheapest, int dearest, int count, string expected)
    {
        Assert.Equal(expected, ResultText.Fares(new ResultFlightsResponse(Id, "PHL", cheapest, dearest, count)));
    }



    private static ResultRowResponse Option(string? level, string? view, int nights)
    {
        return new ResultRowResponse
        (
            Id,
            Id,
            "Grande St. Lucian",
            new DateOnly(2027, 2, 24),
            nights,
            "BF",
            "Beachfront Room",
            level,
            view,
            4918m,
            RegularAmount: null,
            Promotion: null,
            Flights: [],
            4918m,
            ChangeAmount: null,
            IsNew: false,
            MatchesFilters: true
        );
    }
}
