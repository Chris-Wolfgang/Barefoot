using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Searches"/>: the caller's searches, a page at a time, over an API that answers with what
/// each test gives it.
/// </summary>
public sealed class SearchesPageTests : ShellContext
{
    private readonly Queue<HttpResponseMessage> _answers = new();

    private readonly RecordingHttpHandler _handler;



    /// <summary>Registers a client over a handler that hands out the queued answers in order.</summary>
    public SearchesPageTests()
    {
        _handler = new RecordingHttpHandler(_ => _answers.Dequeue());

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
    public void Render_when_the_api_lists_searches_shows_a_row_for_each()
    {
        Answer(PageOf([Search("Spring in Saint Lucia", Ran(1234.5m, -120m)), Search("Never ran", lastRun: null)], next: null, previous: null, first: 0, total: 2));

        var page = Render<Searches>();

        var cells = page
            .FindAll("td, td.searches-name a")
            .Select(cell => cell.TextContent.Trim())
            .ToList();

        Assert.Contains("Spring in Saint Lucia", cells);
        Assert.Contains("12 Jan 2026 \u00b7 Complete", cells);
        Assert.Contains("$1,235", cells);
        Assert.Contains("-$120", cells);
        Assert.Contains("Active", cells);
        Assert.Contains("Never ran", cells);
        Assert.Equal("Showing 1\u20132 of 2", page.Find(".searches-showing").TextContent);
        Assert.EndsWith("/searches", _handler.Requests.Single().Uri.AbsolutePath, StringComparison.Ordinal);
    }



    [Fact]
    public void Render_when_shown_is_headed_as_the_navigation_names_it()
    {
        Answer(PageOf([], next: null, previous: null, first: 0, total: 0));

        var page = Render<Searches>();

        Assert.Equal("Searches", page.Find("h1").TextContent);
    }



    [Fact]
    public void Render_when_the_caller_has_no_searches_invites_the_first()
    {
        Answer(PageOf([], next: null, previous: null, first: 0, total: 0));

        var page = Render<Searches>();

        Assert.Contains("Create your first search", page.Find(".searches-empty").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("td"));
    }



    [Fact]
    public void Next_when_clicked_asks_for_the_page_after_and_previous_for_the_page_before()
    {
        Answer(PageOf([Search("First", lastRun: null)], next: "n1", previous: null, first: 0, total: 2));
        Answer(PageOf([Search("Second", lastRun: null)], next: null, previous: "p2", first: 1, total: 2));
        Answer(PageOf([Search("First", lastRun: null)], next: "n1", previous: null, first: 0, total: 2));

        var page = Render<Searches>();

        Assert.True(Button(page, "Previous").HasAttribute("disabled"));

        Button(page, "Next").Click();

        Assert.Equal("Showing 2\u20132 of 2", page.Find(".searches-showing").TextContent);
        Assert.Equal("after=n1", _handler.Requests[1].Uri.Query.TrimStart('?'));
        Assert.True(Button(page, "Next").HasAttribute("disabled"));

        Button(page, "Previous").Click();

        Assert.Equal("before=p2", _handler.Requests[2].Uri.Query.TrimStart('?'));
        Assert.Equal("Showing 1\u20131 of 2", page.Find(".searches-showing").TextContent);
    }



    [Fact]
    public void Render_when_the_api_answers_a_problem_shows_its_detail_and_trace_and_retry_loads_again()
    {
        Answer(Problem());
        Answer(PageOf([Search("Back again", lastRun: null)], next: null, previous: null, first: 0, total: 1));

        var page = Render<Searches>();

        Assert.Equal("You may not see these searches.", page.Find(".searches-failure").TextContent);
        Assert.Contains("trace-1", page.Find(".searches-trace").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("td"));

        Button(page, "Retry").Click();

        Assert.Contains("Back again", page.FindAll("td, td.searches-name a").Select(cell => cell.TextContent.Trim()));
        Assert.Empty(page.FindAll(".searches-failure"));
    }



    [Fact]
    public void Render_when_the_api_answers_without_a_problem_shows_the_status()
    {
        _answers.Enqueue(new HttpResponseMessage(HttpStatusCode.InternalServerError));

        var page = Render<Searches>();

        Assert.Equal("The API answered 500.", page.Find(".searches-failure").TextContent);
        Assert.Empty(page.FindAll(".searches-trace"));
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<Searches> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private void Answer(HttpResponseMessage answer)
    {
        _answers.Enqueue(answer);
    }



    private static HttpResponseMessage PageOf(IReadOnlyList<SearchResponse> items, string? next, string? previous, int first, int total)
    {
        var page = new Page<SearchResponse>(items, next, previous, first, total);

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(page, ContractsJson.Default.PageSearchResponse));
    }



    private static HttpResponseMessage Problem()
    {
        var problem = new ProblemResponse("https://example.com/errors#auth.forbidden", 403, "You may not see these searches.", "auth.forbidden", "error", "trace-1");

        return RecordingHttpHandler.Json(HttpStatusCode.Forbidden, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }



    private static SearchLastRunResponse Ran(decimal cheapest, decimal change)
    {
        return new SearchLastRunResponse(Guid.NewGuid(), new DateTimeOffset(2026, 1, 12, 6, 12, 0, TimeSpan.Zero), RecentResultStatus.Complete, cheapest, change);
    }



    private static SearchResponse Search(string name, SearchLastRunResponse? lastRun)
    {
        var definition = new SearchDefinition
        {
            Name = name,
            Brand = Brand.Sandals,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            RecurringFirstMonth = 3,
            RecurringFirstDay = 1,
            RecurringLastMonth = 4,
            RecurringLastDay = 15,
        };

        return new SearchResponse(Guid.NewGuid(), Guid.NewGuid(), SearchStatus.Active, 1, definition) { LastRun = lastRun };
    }
}
