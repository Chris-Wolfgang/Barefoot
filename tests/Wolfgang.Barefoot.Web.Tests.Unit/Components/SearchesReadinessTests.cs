using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="Searches"/> over a database that is not ready (Barefoot#124, Barefoot#125): the readiness
/// screens take the page's place, on the first load and on every later one, and nothing is asked while
/// the page is prerendered.
/// </summary>
public sealed class SearchesReadinessTests : ShellContext
{
    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly RecordingHttpHandler _handler;

    /// <summary>What the API answers now; a test changes it as it goes.</summary>
    private Func<HttpResponseMessage> _answer = () => Problem("database.waking");



    public SearchesReadinessTests()
    {
        _handler = new RecordingHttpHandler(_ => _answer());

        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddScoped(_ => Client());
    }



    [Fact]
    public async Task Render_when_the_database_is_waking_shows_warming_up_and_opens_by_itself()
    {
        var page = Render<Searches>();

        Assert.Equal("Loading your searches\u2026", page.Find("[role=status]").TextContent);

        await UntilAsync(page, ".readiness-warming-up");

        Assert.Equal("Warming up. Please wait\u2026", page.Find("h1").TextContent);
        Assert.Empty(page.FindAll(".searches-failure"));

        _answer = List;
        await UntilAsync(page, "td");

        Assert.Equal("Searches", page.Find("h1").TextContent);
        Assert.Empty(page.FindAll(".readiness-warming-up"));
    }



    [Fact]
    public async Task Render_when_the_allowance_is_used_up_names_when_the_site_comes_back_and_retry_opens_the_page()
    {
        _answer = () => Problem("database.quota_exhausted");

        var page = Render<Searches>();

        Assert.Contains("paused until 1 March 2026 00:00 UTC", page.Find(".readiness-sentence").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll(".searches-failure"));

        _answer = List;
        Button(page, "Retry").Click();
        await UntilAsync(page, "td");

        Assert.NotEmpty(page.FindAll("td"));
    }



    [Fact]
    public async Task Render_when_the_database_stays_unavailable_shows_that_and_retry_opens_the_page()
    {
        _answer = () => Problem("database.unavailable");

        var page = Render<Searches>();
        await UntilAsync(page, ".readiness-unavailable");

        Assert.Equal("The API's own words.", page.Find(".readiness-detail").TextContent);
        Assert.Empty(page.FindAll(".searches-failure"));

        _answer = List;
        Button(page, "Retry").Click();
        await UntilAsync(page, "td");

        Assert.NotEmpty(page.FindAll("td"));
    }



    [Fact]
    public async Task Next_when_the_allowance_runs_out_shows_it_and_retry_asks_for_the_same_page()
    {
        _answer = List;
        var page = Render<Searches>();

        _answer = () => Problem("database.quota_exhausted");
        Button(page, "Next").Click();

        Assert.NotEmpty(page.FindAll(".readiness-allowance-used-up"));

        _answer = List;
        Button(page, "Retry").Click();
        await UntilAsync(page, "td");

        Assert.NotEmpty(page.FindAll("td"));
        Assert.Equal(["", "?after=n1", "?after=n1"], _handler.Requests.Select(request => request.Uri.Query));
    }



    [Fact]
    public async Task Retry_when_the_database_has_gone_to_sleep_shows_warming_up()
    {
        _answer = () => Problem("search.not_found");
        var page = Render<Searches>();
        Assert.NotEmpty(page.FindAll(".searches-failure"));

        _answer = () => Problem("database.waking");
        Button(page, "Retry").Click();
        await UntilAsync(page, ".readiness-warming-up");

        Assert.Empty(page.FindAll(".searches-failure"));
    }



    [Theory]
    [InlineData("database.missing_migration")]
    [InlineData("database.newer_schema")]
    public void Render_when_the_schema_does_not_match_keeps_the_failed_state(string code)
    {
        _answer = () => Problem(code);

        var page = Render<Searches>();

        Assert.Equal("The API's own words.", page.Find(".searches-failure").TextContent);
    }



    [Fact]
    public void Render_when_the_call_fails_with_no_answer_leaves_it_to_the_layout()
    {
        var failure = new InvalidOperationException("No answer came.");
        _answer = () => throw failure;

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => Render<Searches>()));
    }



    [Fact]
    public void Render_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        _answer = () => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Assert.Equal(HttpStatusCode.Unauthorized, Assert.Throws<ApiCallException>(() => Render<Searches>()).Status);
    }



    [Fact]
    public async Task Prerender_when_the_page_is_asked_for_does_not_query_the_API()
    {
        _answer = List;
        await using var app = new WebApplicationFactory<Program>();
        await using var host = app.WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddScoped(_ => Client())));
        using var browser = host.CreateClient();

        var html = await browser.GetStringAsync(new Uri("/searches", UriKind.Relative));

        Assert.Contains("Loading your searches", html, StringComparison.Ordinal);
        Assert.Empty(_handler.Requests);
    }



    private ApiClient.ApiClient Client()
    {
        return ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), _clock);
    }



    /// <summary>Moves the clock on until the page shows what <paramref name="selector"/> names: the client waits between two sends, on this clock.</summary>
    private async Task UntilAsync(IRenderedComponent<Searches> page, string selector)
    {
        var turn = 0;
        while (page.FindAll(selector).Count == 0)
        {
            turn++;
            Assert.True(turn <= 1_000, $"The page never showed {selector}.");

            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), CancellationToken.None);
        }
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<Searches> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private static HttpResponseMessage List()
    {
        var definition = new SearchDefinition { Name = "Spring", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring };
        var search = new SearchResponse(Guid.NewGuid(), Guid.NewGuid(), SearchStatus.Active, 1, definition);
        var page = new Page<SearchResponse>([search], "n1", PreviousCursor: null, 0, 2);

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(page, ContractsJson.Default.PageSearchResponse));
    }



    /// <summary>A <c>503</c> with <paramref name="code"/> that says to come back on 1 March 2026.</summary>
    private static HttpResponseMessage Problem(string code)
    {
        var problem = new ProblemResponse("https://example.com/errors", 503, "The API's own words.", code, "error", "trace-1");
        var answer = RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
        answer.Headers.RetryAfter = new RetryConditionHeaderValue(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));

        return answer;
    }
}
