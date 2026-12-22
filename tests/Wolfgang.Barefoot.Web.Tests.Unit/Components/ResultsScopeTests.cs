using Bunit;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Results"/>: the switch between the digest filters' matches and everything found, and the
/// summary above the rows (Barefoot#96).
/// </summary>
public sealed class ResultsScopeTests : ResultsContext
{
    private static readonly DateTimeOffset Previous = new(2026, 11, 1, 10, 10, 0, TimeSpan.Zero);

    private ResultSummaryResponse _summary = new
    (
        62,
        214,
        4918m,
        new CheapestTotalResponse(6142m, "Grande St. Lucian", new DateOnly(2027, 2, 24), "PHL"),
        -486m,
        Previous,
        []
    );



    public ResultsScopeTests()
    {
        Answer = path => path.EndsWith("/summary", StringComparison.Ordinal)
            ? Json(_summary, ContractsJson.Default.ResultSummaryResponse)
            : Healthy(path);
    }



    [Fact]
    public void Scope_when_the_run_is_opened_shows_both_counts_with_the_matches_chosen()
    {
        var page = Open(Spring);

        Assert.Equal("Show", page.Find(".results-scope").GetAttribute("aria-label"));
        Assert.Equal("true", Button(page, "Matching my digest filters 62").GetAttribute("aria-pressed"));
        Assert.Equal("false", Button(page, "Everything found 214").GetAttribute("aria-pressed"));
        Assert.Equal($"results/{Latest}?scope=0&sort=totalAmount", Asked[^1]);
    }



    [Fact]
    public void Scope_when_switched_asks_for_the_first_page_of_those_rows_alone()
    {
        var page = Open(Spring);
        var asked = Asked.Count;

        Button(page, "Everything found 214").Click();

        Assert.Equal([$"results/{Latest}?scope=1&sort=totalAmount"], Asked.Skip(asked));
        Assert.Equal("true", Button(page, "Everything found 214").GetAttribute("aria-pressed"));
        Assert.Equal("false", Button(page, "Matching my digest filters 62").GetAttribute("aria-pressed"));

        Button(page, "Matching my digest filters 62").Click();

        Assert.Equal($"results/{Latest}?scope=0&sort=totalAmount", Asked[^1]);
    }



    [Fact]
    public async Task Scope_when_another_run_is_chosen_is_kept_and_its_summary_is_read()
    {
        var page = Open(Spring);
        Button(page, "Everything found 214").Click();
        _summary = _summary with { MatchCount = 3, FoundCount = 9 };

        await ChooseAsync<ResultRunResponse>(page, "Run", Earlier.ToString());

        Assert.Equal($"results/{Earlier}?scope=1&sort=totalAmount", Asked[^1]);
        Assert.Contains($"results/{Earlier}/summary", Asked);
        Assert.Equal("true", Button(page, "Everything found 9").GetAttribute("aria-pressed"));
    }



    [Fact]
    public void Summary_when_the_run_has_matches_gives_the_cheapest_prices_and_the_change()
    {
        var page = Open(Spring);

        Assert.Equal
        (
            "62 of 214 room options match your digest filters cheapest room $4,918 cheapest incl. flights $6,142 (Grande St. Lucian, Wed 24 Feb 2027, from PHL) \u25bc $486 cheaper vs Sun 1 Nov 2026",
            Summary(page)
        );
        Assert.Equal("searches-cheaper", page.Find(".results-summary > li:nth-child(4)").ClassName);
    }



    [Fact]
    public void Summary_when_a_resort_was_offline_warns_of_it()
    {
        _summary = _summary with { OfflineResorts = ["Halcyon Beach"] };

        var page = Open(Spring);

        Assert.Equal("1 resort offline \u2014 Halcyon Beach was not looked up", page.Find(".results-offline-note").TextContent);
    }



    [Fact]
    public void Summary_when_nothing_matched_leaves_out_the_cheapest_prices_and_offers_everything()
    {
        _summary = new ResultSummaryResponse(0, 5, null, null, null, null, []);
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);

        var page = Open(Spring);

        Assert.Equal("0 of 5 room options match your digest filters", Summary(page));
        Assert.Equal("None of the 5 room options this run found match your digest filters.", page.Find(".results-empty").TextContent);

        Button(page, "Show everything found").Click();

        Assert.Equal($"results/{Latest}?scope=1&sort=totalAmount", Asked[^1]);
    }



    [Fact]
    public void Summary_when_the_run_found_nothing_says_so_without_offering_everything()
    {
        _summary = new ResultSummaryResponse(0, 0, null, null, null, null, []);
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);

        var page = Open(Spring);

        Assert.Equal("This run found no rooms.", page.Find(".results-empty").TextContent);
        Assert.Empty(page.FindAll("fluent-button").Where(button => button.TextContent.Contains("Show everything", StringComparison.Ordinal)));
    }



    [Fact]
    public void Summary_when_everything_found_is_empty_says_the_run_found_no_rooms()
    {
        Rows = new Page<ResultRowResponse>([], null, null, 0, 0);
        var page = Open(Spring);
        Button(page, "Everything found 214").Click();

        Assert.Equal("This run found no rooms.", page.Find(".results-empty").TextContent);
    }



    /// <summary>The items of the summary, one space between them.</summary>
    private static string Summary(IRenderedComponent<Results> page)
    {
        return string.Join(' ', page.FindAll(".results-summary li").Select(item => item.TextContent.Trim()));
    }
}
