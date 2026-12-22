using System.IO.Pipelines;
using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;
using Wolfgang.Barefoot.Web.Components.Readiness;
using Wolfgang.Barefoot.Web.Tests.Unit.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="RunHistory"/>: the runs that are over, a page at a time, over an API that answers the
/// person's own profile and then each page of runs from a queue, for a browser in New York.
/// </summary>
public sealed class RunHistoryPageTests : ShellContext
{
    private static readonly DateTimeOffset StartedUtc = new(2026, 11, 4, 11, 0, 0, TimeSpan.Zero);

    private readonly Queue<HttpResponseMessage> _pages = new();

    private readonly RecordingHttpHandler _handler;

    private readonly FakeTimeProvider _clock = TestClock.Create();

    /// <summary>What the API answers once the queued pages are used up.</summary>
    private Func<HttpResponseMessage>? _otherwise;



    /// <summary>Registers a client whose profile answer has no time zone, so the browser's is used.</summary>
    public RunHistoryPageTests()
    {
        _handler = new RecordingHttpHandler(AnswerTo);

        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), _clock));

        JSInterop
            .SetupModule(BrowserTimeZone.Module)
            .Setup<string?>(BrowserTimeZone.Function)
            .SetResult("America/New_York");
    }



    [Fact]
    public void Route_when_read_is_the_runs_address()
    {
        var route = Assert.Single(typeof(RunHistory).GetCustomAttributes(typeof(RouteAttribute), inherit: false).Cast<RouteAttribute>());

        Assert.Equal("/runs", route.Template);
    }



    [Fact]
    public void Render_when_the_api_lists_runs_shows_started_outcome_duration_lookups_flight_sets_and_digests()
    {
        Answer(PageOf([Run(), Run() with { Id = Guid.NewGuid(), Status = RunStatus.Incomplete, DurationMinutes = null, FlightSets = new WorkProgress(36, 38, 0), SentDigestCount = 0, SecondsPerLookup = null }], next: null, previous: null, total: 2));

        var page = Render<RunHistory>();

        var rows = RowTexts(page);
        Assert.Equal
        (
            [
                "Wed 4 Nov 2026, 06:00 scheduled | Complete | 41 min | 212 | 38 | 9 sent \u00b7 2 failed",
                "11.6 s per lookup",
                "Wed 4 Nov 2026, 06:00 scheduled | Incomplete | \u2014 | 212 | 36 of 38 | 0 sent \u00b7 2 failed",
            ],
            rows
        );
        Assert.Equal("Runs", page.Find("h1").TextContent);
        Assert.Equal("Showing 1\u20132 of 2", page.Find(".past-runs-showing").TextContent);
        Assert.Equal("Times are in the time zone America/New_York.", page.Find(".past-runs-zone").TextContent);
        Assert.Single(_handler.Requests, request => request.Uri.AbsolutePath.EndsWith("/runs", StringComparison.Ordinal));
    }



    [Fact]
    public void Render_when_a_run_stopped_early_puts_its_note_on_a_line_under_its_row()
    {
        Answer(PageOf([Run() with { Status = RunStatus.Failed, Note = "Breaker tripped: 5 timeouts in a row.", SecondsPerLookup = null }], next: null, previous: null, total: 1));

        var page = Render<RunHistory>();

        var bodies = page.FindAll("tbody");
        var body = Assert.Single(bodies);
        Assert.Equal(2, body.Children.Length);
        Assert.Equal("6", body.Children[1].Children[0].GetAttribute("colspan"));
        Assert.Equal("Breaker tripped: 5 timeouts in a row.", page.Find(".past-runs-note").TextContent);
    }



    [Fact]
    public void Render_when_a_run_has_no_note_and_no_pace_has_no_line_under_it()
    {
        Answer(PageOf([Run() with { SecondsPerLookup = null }], next: null, previous: null, total: 1));

        var page = Render<RunHistory>();

        Assert.Single(page.Find("tbody").Children);
        Assert.Empty(page.FindAll(".past-runs-note-row"));
    }



    [Fact]
    public void Render_when_no_run_is_over_says_so()
    {
        Answer(PageOf([], next: null, previous: null, total: 0));

        var page = Render<RunHistory>();

        Assert.Equal("No run is over yet. Each one is listed here once it ends.", page.Find(".past-runs-empty").TextContent);
        Assert.Empty(page.FindAll("table"));
    }



    [Fact]
    public void Next_when_clicked_asks_for_the_page_after_and_previous_for_the_page_before()
    {
        Answer(PageOf([Run()], next: "n1", previous: null, total: 2));
        Answer(PageOf([Run()], next: null, previous: "p2", total: 2, first: 1));
        Answer(PageOf([Run()], next: "n1", previous: null, total: 2));

        var page = Render<RunHistory>();

        Assert.True(Button(page, "Previous").HasAttribute("disabled"));

        Button(page, "Next").Click();

        Assert.Equal("after=n1", _handler.Requests[^1].Uri.Query.TrimStart('?'));
        Assert.Equal("Showing 2\u20132 of 2", page.Find(".past-runs-showing").TextContent);
        Assert.True(Button(page, "Next").HasAttribute("disabled"));

        Button(page, "Previous").Click();

        Assert.Equal("before=p2", _handler.Requests[^1].Uri.Query.TrimStart('?'));
        Assert.Equal("Showing 1\u20131 of 2", page.Find(".past-runs-showing").TextContent);
        Assert.Single(_handler.Requests, request => request.Uri.AbsolutePath.EndsWith("/users/me", StringComparison.Ordinal));
    }



    [Fact]
    public void Render_when_the_api_refuses_shows_its_detail_and_trace_and_retry_loads_again()
    {
        Answer(Problem(HttpStatusCode.Forbidden, "access.forbidden"));
        Answer(PageOf([Run()], next: null, previous: null, total: 1));

        var page = Render<RunHistory>();

        Assert.Equal("Only an Admin may read runs.", page.Find(".past-runs-failure").TextContent);
        Assert.Contains("trace-1", page.Find(".past-runs-trace").TextContent, StringComparison.Ordinal);
        Assert.Empty(page.FindAll("table"));

        Button(page, "Retry").Click();

        Assert.Empty(page.FindAll(".past-runs-failure"));
        Assert.Single(page.FindAll("tbody"));
    }



    [Fact]
    public void Render_when_the_api_answers_without_a_problem_shows_the_status()
    {
        Answer(new HttpResponseMessage(HttpStatusCode.BadGateway));

        var page = Render<RunHistory>();

        Assert.Equal("The API answered 502.", page.Find(".past-runs-failure").TextContent);
        Assert.Empty(page.FindAll(".past-runs-trace"));
    }



    [Fact]
    public void Render_when_the_sign_in_is_over_lets_the_answer_through()
    {
        Answer(new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var thrown = Assert.Throws<ApiClient.ApiCallException>(() => Render<RunHistory>());

        Assert.Equal(HttpStatusCode.Unauthorized, thrown.Status);
    }



    [Fact]
    public async Task Render_when_the_database_is_unavailable_shows_that_in_place_of_the_page()
    {
        _otherwise = () => Problem(HttpStatusCode.ServiceUnavailable, "database.unavailable");

        var page = Render<RunHistory>();

        for (var turn = 0; page.FindComponents<DatabaseUnavailable>().Count == 0; turn++)
        {
            Assert.True(turn <= 1_000, "The page never showed the database as unavailable.");
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), CancellationToken.None);
        }

        Assert.Empty(page.FindAll("#past-runs-heading"));
        Assert.Empty(page.FindAll(".past-runs-failure"));
    }



    [Fact]
    public async Task Render_when_the_answer_has_not_come_says_it_is_loading_and_then_shows_it()
    {
        var pending = new Pipe();
        Answer(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pending.Reader.AsStream()) });

        var page = Render<RunHistory>();

        Assert.Equal("Loading the runs\u2026", page.Find("[role=status]").TextContent);

        var json = JsonSerializer.SerializeToUtf8Bytes(new Page<RunHistoryResponse>([Run()], null, null, 0, 1), ContractsJson.Default.PageRunHistoryResponse);
        await pending.Writer.WriteAsync(json, CancellationToken.None);
        await pending.Writer.CompleteAsync();

        page.WaitForAssertion(() => Assert.Single(page.FindAll("tbody")));
    }



    private HttpResponseMessage AnswerTo(HttpRequestMessage request)
    {
        if (request.RequestUri!.AbsolutePath.EndsWith("/users/me", StringComparison.Ordinal))
        {
            return ApiAnswers.Recorded();
        }

        // The card of the run in flight asks on its own; no run is in progress here.
        if (request.RequestUri.AbsolutePath.EndsWith("/runs/current", StringComparison.Ordinal))
        {
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }

        return _pages.Count > 0
            ? _pages.Dequeue()
            : _otherwise!();
    }



    private void Answer(HttpResponseMessage answer)
    {
        _pages.Enqueue(answer);
    }



    private static IElement Button(IRenderedComponent<RunHistory> page, string text)
    {
        return page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private static List<string> RowTexts(IRenderedComponent<RunHistory> page)
    {
        return page
            .FindAll("tbody tr")
            .Select(row => string.Join(" | ", row.Children.Select(TextOf)))
            .ToList();
    }



    private static string TextOf(IElement cell)
    {
        var parts = cell
            .Descendants<IText>()
            .Select(text => text.Data.Trim())
            .Where(text => text.Length > 0);

        return string.Join(' ', parts);
    }



    private static HttpResponseMessage PageOf(IReadOnlyList<RunHistoryResponse> items, string? next, string? previous, int total, int first = 0)
    {
        var page = new Page<RunHistoryResponse>(items, next, previous, first, total);

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(page, ContractsJson.Default.PageRunHistoryResponse));
    }



    private static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        var problem = new ProblemResponse("about:blank", (int)status, "Only an Admin may read runs.", code, "error", "trace-1");

        return RecordingHttpHandler.Json(status, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }



    private static RunHistoryResponse Run()
    {
        return new RunHistoryResponse
        (
            Guid.NewGuid(),
            "scheduled",
            StartedUtc,
            ResumedUtc: null,
            RunStatus.Complete,
            DurationMinutes: 41,
            new WorkProgress(212, 212, 0),
            new WorkProgress(38, 38, 0),
            SentDigestCount: 9,
            FailedDigestCount: 2,
            SecondsPerLookup: 11.6m,
            Note: null
        );
    }
}
