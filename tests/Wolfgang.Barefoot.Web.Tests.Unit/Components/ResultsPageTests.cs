using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Components.Readiness;
using Wolfgang.Barefoot.Web.Tests.Unit.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary><see cref="Results"/>: the pickers and what the address opens (Barefoot#95).</summary>
public sealed class ResultsPageTests : ResultsContext
{
    [Fact]
    public void Route_when_read_is_the_address_of_the_page_and_the_one_a_digest_links()
    {
        var routes = typeof(Results)
            .GetCustomAttributes(typeof(RouteAttribute), inherit: false)
            .Cast<RouteAttribute>()
            .Select(route => route.Template)
            .Order(StringComparer.Ordinal);

        Assert.Equal(["/results", "/searches/{SearchId:guid}/results"], routes);
    }



    [Fact]
    public void Open_when_the_address_names_no_search_asks_for_one()
    {
        var page = Open(searchId: null);

        Assert.Equal("Results", page.Find("h1").TextContent);
        Assert.Equal("Choose a search to see what its runs found.", page.Find(".results-empty").TextContent);
        Assert.Equal(["searches?size=200"], Asked);
        Assert.Equal(["Spring", "Autumn"], Picker<SearchResponse>(page, "Search name").Items!.Select(search => search.Definition.Name));
        Assert.Null(Picker<SearchResponse>(page, "Search name").Value);
        Assert.Empty(page.FindAll("table"));
    }



    [Fact]
    public void Open_when_the_person_has_no_searches_says_so()
    {
        Searches.Clear();

        var page = Open(searchId: null);

        Assert.StartsWith("You have no searches yet.", page.Find(".results-empty").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindComponents<FluentSelect<SearchResponse, string>>());
    }



    [Fact]
    public void Open_when_the_address_names_a_search_chooses_its_latest_run()
    {
        var page = Open(Spring);

        Assert.Equal
        (
            [
                "searches?size=200",
                "users/me",
                $"searches/{Spring}/runs?size=200",
            ],
            Asked.Take(3)
        );
        Assert.Equal(Spring.ToString(), Picker<SearchResponse>(page, "Search name").Value);
        Assert.Equal(Latest.ToString(), Picker<ResultRunResponse>(page, "Run").Value);
        Assert.Contains("Wed 4 Nov 2026, 06:12 \u00b7 Complete \u00b7 latest", page.Markup, StringComparison.Ordinal);
        Assert.Contains("Sun 1 Nov 2026, 05:10 \u00b7 Incomplete<", page.Markup, StringComparison.Ordinal);
        Assert.Equal("Run times are in the time zone America/New_York.", page.Find(".results-zone").TextContent);
        Assert.Empty(page.FindAll("[role=status]"));
    }



    [Fact]
    public void Open_when_the_person_chose_a_time_zone_shows_the_runs_in_it()
    {
        Answer = path => string.Equals(path, "users/me", StringComparison.Ordinal)
            ? InZone("Europe/London")
            : Healthy(path);

        var page = Open(Spring);

        Assert.Equal("Run times are in the time zone Europe/London.", page.Find(".results-zone").TextContent);
        Assert.Contains("Wed 4 Nov 2026, 11:12", page.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public void Open_when_the_chosen_time_zone_is_not_known_uses_the_devices()
    {
        Answer = path => string.Equals(path, "users/me", StringComparison.Ordinal)
            ? InZone("Nowhere/Else")
            : Healthy(path);

        var page = Open(Spring);

        Assert.Equal("Run times are in the time zone America/New_York.", page.Find(".results-zone").TextContent);
    }



    [Fact]
    public void Open_when_the_address_names_a_run_chooses_that_run()
    {
        var page = Open(Spring, Earlier.ToString());

        Assert.Equal(Earlier.ToString(), Picker<ResultRunResponse>(page, "Run").Value);
    }



    [Theory]
    [InlineData("95000000-0000-4000-8000-000000000099")]
    [InlineData("nonsense")]
    public void Open_when_the_run_is_not_one_of_the_search_says_so_and_offers_its_own(string run)
    {
        var page = Open(Spring, run);

        Assert.StartsWith("This search has no run with the id in the address.", page.Find(".results-no-run").TextContent, StringComparison.Ordinal);
        Assert.Null(Picker<ResultRunResponse>(page, "Run").Value);
        Assert.DoesNotContain(Asked, path => path.StartsWith("results/", StringComparison.Ordinal));
        Assert.Empty(page.FindAll("table"));
    }



    [Fact]
    public void Open_when_the_search_is_not_the_persons_shows_what_the_api_said_and_retry_asks_again()
    {
        Answer = path => path.Contains("/runs", StringComparison.Ordinal)
            ? Problem(HttpStatusCode.NotFound, "search.not_found", "There is no such search.")
            : Healthy(path);

        var page = Open(Guid.Parse("95000000-0000-4000-8000-000000000077"));

        Assert.Equal("There is no such search.", page.Find(".results-failure").TextContent);
        Assert.Contains("trace-1", page.Find(".results-trace").TextContent, StringComparison.Ordinal);
        Assert.Equal(2, Picker<SearchResponse>(page, "Search name").Items!.Count());

        Answer = Healthy;
        Button(page, "Retry").Click();

        Assert.Empty(page.FindAll(".results-failure"));
        Assert.Equal(Latest.ToString(), Picker<ResultRunResponse>(page, "Run").Value);
    }



    [Fact]
    public void Open_when_the_api_answers_without_a_problem_shows_the_status()
    {
        Answer = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

        var page = Open(Spring);

        Assert.Equal("The API answered 500.", page.Find(".results-failure").TextContent);
        Assert.Empty(page.FindAll(".results-trace"));
    }



    [Fact]
    public void Open_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        Answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        var failure = Assert.Throws<ApiCallException>(() => Open(Spring));

        Assert.Equal(HttpStatusCode.Unauthorized, failure.Status);
    }



    [Fact]
    public void Open_when_the_allowance_is_used_up_shows_the_readiness_page()
    {
        Answer = _ => Problem(HttpStatusCode.ServiceUnavailable, DatabaseErrors.QuotaExhausted.Name, "Used up.");

        var page = Open(Spring);

        Assert.Single(page.FindComponents<AllowanceUsedUp>());
        Assert.Empty(page.FindAll(".results-failure"));
    }



    [Fact]
    public void Open_when_the_search_never_ran_says_so()
    {
        Runs.Clear();

        var page = Open(Spring);

        Assert.Equal("This search has not run yet.", page.Find(".results-empty").TextContent);
        Assert.Empty(page.FindAll(".results-zone"));
    }



    [Fact]
    public async Task Run_when_chosen_goes_to_its_address_and_asks_for_no_runs_again()
    {
        var page = Open(Spring);

        await ChooseAsync<ResultRunResponse>(page, "Run", Earlier.ToString());

        Assert.Equal($"searches/{Spring}/results?run={Earlier}", Address());
        Assert.Equal(Earlier.ToString(), Picker<ResultRunResponse>(page, "Run").Value);
        Assert.Single(Asked, path => path.Contains("/runs?", StringComparison.Ordinal));
    }



    [Fact]
    public async Task Search_when_chosen_goes_to_its_address_and_shows_its_latest_run()
    {
        var page = Open(Spring);
        var asked = Asked.Count;

        await ChooseAsync<SearchResponse>(page, "Search name", Autumn.ToString());
        Assert.Equal($"searches/{Autumn}/results", Address());

        // The router gives the page the search of the new address.
        page.Render(parameters => parameters.Add(results => results.SearchId, Autumn));

        Assert.Equal($"searches/{Autumn}/runs?size=200", Asked[asked]);
        Assert.Equal(Autumn.ToString(), Picker<SearchResponse>(page, "Search name").Value);
    }



    [Fact]
    public async Task Picker_when_the_choice_is_the_one_shown_stays_where_it_is()
    {
        var page = Open(Spring);
        var asked = Asked.Count;

        await ChooseAsync<SearchResponse>(page, "Search name", Spring.ToString());
        await ChooseAsync<SearchResponse>(page, "Search name", value: null);
        await ChooseAsync<ResultRunResponse>(page, "Run", Latest.ToString());
        await ChooseAsync<ResultRunResponse>(page, "Run", value: null);
        page.Render(parameters => parameters.Add(results => results.SearchId, Spring));

        Assert.Equal("results", Address());
        Assert.Equal(asked, Asked.Count);
    }



    private static HttpResponseMessage InZone(string timeZoneId)
    {
        using var recorded = ApiAnswers.Recorded();
        using var body = recorded.Content.ReadAsStream(CancellationToken.None);
        var person = JsonSerializer.Deserialize(body, ContractsJson.Default.UserResponse)!;

        return Json(person with { TimeZoneId = timeZoneId }, ContractsJson.Default.UserResponse);
    }
}
