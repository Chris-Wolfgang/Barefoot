using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Home"/> (Barefoot#113): a person with no searches is given one action, "Create your
/// first search", and nothing empty; a person with searches is sent to them.
/// </summary>
public sealed class HomePageTests : ShellContext
{
    private readonly Queue<HttpResponseMessage> _answers = new();

    private readonly RecordingHttpHandler _handler;



    /// <summary>
    /// Registers a client over a handler that hands out the queued answers in order, then answers that
    /// the database is waking.
    /// </summary>
    public HomePageTests()
    {
        _handler = new RecordingHttpHandler(_ => _answers.Count > 0 ? _answers.Dequeue() : Waking());

        Services.AddSingleton<TimeProvider>(TestClock.Create());
        Services.AddScoped
        (
            _ => ApiClient.ApiClient.Create
            (
                _handler.Client(new Uri("https://api.example.com/")),
                new FixedTokenProvider("token"),
                TestClock.Create()
            )
        );
    }



    [Fact]
    public void Render_when_the_caller_has_no_searches_offers_only_the_first()
    {
        _answers.Enqueue(Count(0));

        var page = Render<Home>();

        var link = Assert.Single(page.FindAll("a"));
        Assert.Equal("Create your first search", link.TextContent);
        Assert.Equal("/searches/new", link.GetAttribute("href"));
        Assert.Empty(page.FindAll("fluent-button"));
        Assert.Empty(page.FindAll("[role=status]"));
    }



    [Fact]
    public void Render_when_the_caller_has_searches_links_them_and_not_the_first()
    {
        _answers.Enqueue(Count(3));

        var page = Render<Home>();

        var link = Assert.Single(page.FindAll("a"));
        Assert.Equal("/searches", link.GetAttribute("href"));
        Assert.Empty(page.FindAll(".home-first-search"));
        Assert.Equal("Barefoot Vacation", page.Find("h1").TextContent);
    }



    [Fact]
    public void Render_when_asked_lists_one_search_of_every_status()
    {
        _answers.Enqueue(Count(1));

        Render<Home>();

        var request = Assert.Single(_handler.Requests);
        Assert.EndsWith("/searches", request.Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("size=1", request.Uri.Query.TrimStart('?'));
    }



    [Fact]
    public void Render_when_the_api_answers_a_problem_shows_its_detail_and_trace_and_retry_loads_again()
    {
        _answers.Enqueue(Problem());
        _answers.Enqueue(Count(0));

        var page = Render<Home>();

        Assert.Equal("You may not see these searches.", page.Find(".home-failure").TextContent);
        Assert.Contains("trace-1", page.Find(".home-trace").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("a"));

        page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), "Retry", StringComparison.Ordinal))
            .Click();

        Assert.Equal("Create your first search", page.Find("a").TextContent);
        Assert.Empty(page.FindAll(".home-failure"));
    }



    [Fact]
    public void Render_when_the_api_answers_without_a_problem_shows_the_status()
    {
        _answers.Enqueue(new HttpResponseMessage(HttpStatusCode.BadGateway));

        var page = Render<Home>();

        Assert.Equal("The API answered 502.", page.Find(".home-failure").TextContent);
        Assert.Empty(page.FindAll(".home-trace"));
    }



    [Fact]
    public void Render_when_the_database_is_waking_says_the_page_is_loading()
    {
        var page = Render<Home>();

        Assert.Equal("Loading\u2026", page.Find("[role=status]").TextContent);
        Assert.Empty(page.FindAll("a"));
    }



    private static HttpResponseMessage Count(int total)
    {
        var page = new Page<SearchResponse>([], NextCursor: null, PreviousCursor: null, FirstItemIndex: 0, total);

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(page, ContractsJson.Default.PageSearchResponse));
    }



    private static HttpResponseMessage Problem()
    {
        var problem = new ProblemResponse("https://example.com/errors#auth.forbidden", 403, "You may not see these searches.", "auth.forbidden", "error", "trace-1");

        return RecordingHttpHandler.Json(HttpStatusCode.Forbidden, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }



    private static HttpResponseMessage Waking()
    {
        var problem = new ProblemResponse("https://example.com/errors", 503, "The API's own words.", "database.waking", "error", "trace-2");

        return RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }
}
