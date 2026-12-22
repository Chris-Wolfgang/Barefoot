using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary><see cref="ResultText"/>: the words of the scope switch and the summary (Barefoot#96).</summary>
public sealed class ResultSummaryTextTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

    private static readonly ResultSummaryResponse Summary = new(62, 214, null, null, null, null, []);



    [Fact]
    public void Scopes_when_listed_put_the_matches_first_each_with_its_count()
    {
        Assert.Equal
        (
            [(ResultScope.MatchingFilters, "Matching my digest filters", 62), (ResultScope.Everything, "Everything found", 214)],
            ResultText.Scopes(Summary)
        );
    }



    [Theory]
    [InlineData(62, 214, "62 of 214 room options match your digest filters")]
    [InlineData(1, 1, "1 of 1 room option matches your digest filters")]
    [InlineData(0, 1, "0 of 1 room option matches your digest filters")]
    [InlineData(1, 2, "1 of 2 room options match your digest filters")]
    public void Matches_when_counted_agree_with_their_numbers(int matchCount, int foundCount, string expected)
    {
        Assert.Equal(expected, ResultText.Matches(Summary with { MatchCount = matchCount, FoundCount = foundCount }));
    }



    [Theory]
    [InlineData("PHL", "(Grande St. Lucian, Wed 24 Feb 2027, from PHL)")]
    [InlineData(null, "(Grande St. Lucian, Wed 24 Feb 2027, room only)")]
    public void Where_when_written_names_the_resort_the_day_and_the_airport(string? airportCode, string expected)
    {
        var cheapest = new CheapestTotalResponse(6142m, "Grande St. Lucian", new DateOnly(2027, 2, 24), airportCode);

        Assert.Equal(expected, ResultText.Where(cheapest));
    }



    [Theory]
    [InlineData(-486, "\u25bc $486 cheaper vs Sun 1 Nov 2026")]
    [InlineData(60, "\u25b2 $60 dearer vs Sun 1 Nov 2026")]
    [InlineData(0, "unchanged vs Sun 1 Nov 2026")]
    public void Change_when_there_is_a_previous_run_says_which_way_in_words(int amount, string expected)
    {
        var summary = Summary with { ChangeAmount = amount, PreviousCapturedUtc = new DateTimeOffset(2026, 11, 2, 3, 0, 0, TimeSpan.Zero) };

        Assert.Equal(expected, ResultText.Change(summary, NewYork));
    }



    [Fact]
    public void Change_when_there_is_nothing_to_compare_with_is_left_out()
    {
        Assert.Null(ResultText.Change(Summary, NewYork));
        Assert.Null(ResultText.Change(Summary with { ChangeAmount = 5m }, NewYork));
        Assert.Null(ResultText.Change(Summary with { PreviousCapturedUtc = DateTimeOffset.UnixEpoch }, NewYork));
    }



    [Fact]
    public void Offline_when_several_resorts_were_offline_names_them_all()
    {
        Assert.Equal("1 resort offline \u2014 Halcyon Beach was not looked up", ResultText.Offline(["Halcyon Beach"]));
        Assert.Equal("2 resorts offline \u2014 Halcyon Beach, Regency La Toc were not looked up", ResultText.Offline(["Halcyon Beach", "Regency La Toc"]));
    }



    [Fact]
    public void NoMatches_when_written_counts_what_the_run_found()
    {
        Assert.Equal("None of the 214 room options this run found match your digest filters.", ResultText.NoMatches(Summary));
        Assert.Equal("None of the 1 room option this run found match your digest filters.", ResultText.NoMatches(Summary with { FoundCount = 1 }));
    }
}
