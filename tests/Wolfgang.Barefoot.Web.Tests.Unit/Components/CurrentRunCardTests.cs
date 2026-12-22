using System.Net;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Pages;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="CurrentRunCard"/> (Barefoot#117): the run in flight over an API that answers with what each
/// test gives it, refreshed every 30 seconds only while its last load showed a run in progress.
/// </summary>
public sealed class CurrentRunCardTests : ShellContext
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly Queue<Func<HttpResponseMessage>> _answers = new();

    private readonly RecordingHttpHandler _handler;



    public CurrentRunCardTests()
    {
        _handler = new RecordingHttpHandler(_ => _answers.Dequeue()());

        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddScoped
        (
            _ => ApiClient.ApiClient.Create
            (
                _handler.Client(new Uri("https://api.example.com/")),
                new FixedTokenProvider("token"),
                _clock
            )
        );
    }



    [Fact]
    public void Render_when_a_run_is_in_progress_shows_its_work_its_searches_and_the_scraper()
    {
        Answer(InProgress);

        var page = Render<CurrentRunCard>();

        Assert.Equal("Run in flight, started 14 Jan 2026, 11:34 UTC", page.Find("h2").TextContent);
        Assert.Equal("scheduled \u00b7 26 min so far", page.FindAll(".run-in-flight-meta")[0].TextContent);
        Assert.Equal("Scraper: NUC \u00b7 last claim 8 s ago", page.Find(".run-in-flight-seen").TextContent);

        var work = page.FindAll(".run-in-flight-work");
        Assert.Contains("Room lookups", work[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("132 of 212", work[0].TextContent, StringComparison.Ordinal);
        Assert.Contains("2 failed", work[0].TextContent, StringComparison.Ordinal);
        Assert.Equal("62", work[0].QuerySelector("progress")!.GetAttribute("value"));
        Assert.Contains("0 of 38", work[1].TextContent, StringComparison.Ordinal);
        Assert.Contains("start when room lookups finish", work[1].TextContent, StringComparison.Ordinal);

        var cells = page
            .FindAll("td")
            .Select(cell => cell.TextContent.Trim())
            .ToList();
        Assert.Equal(["Jamaica, late April", "Alice Smith", "Exploded", "31 of 34", "High"], cells);
        Assert.EndsWith("/runs/current", _handler.Requests.Single().Uri.AbsolutePath, StringComparison.Ordinal);
    }



    [Fact]
    public void Render_when_the_run_has_no_searches_shows_no_table()
    {
        Answer(() => Json(Run([])));

        var page = Render<CurrentRunCard>();

        Assert.NotEmpty(page.FindAll(".run-in-flight-work"));
        Assert.Empty(page.FindAll("table"));
    }



    [Fact]
    public void Render_when_no_run_is_in_progress_shows_no_card()
    {
        Answer(NoRun);

        var page = Render<CurrentRunCard>();

        Assert.Empty(page.FindAll(".run-in-flight, .run-in-flight-loading"));
    }



    [Fact]
    public void Render_when_shown_has_no_start_button()
    {
        Answer(InProgress);

        var page = Render<CurrentRunCard>();

        Assert.Empty(page.FindAll("fluent-button, button"));
        Assert.DoesNotContain("Start", page.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public void Render_when_shown_before_the_answer_says_it_is_loading()
    {
        // The client waits on the clock before it sends again, so the first answer leaves the page loading.
        Answer(() => Problem("database.waking"));
        Answer(() => Problem("database.waking"));

        var page = Render<CurrentRunCard>();

        Assert.Equal("Checking for a run in progress\u2026", page.Find("[role=status]").TextContent);
    }



    [Fact]
    public async Task Refresh_when_a_run_was_shown_asks_again_after_30_seconds()
    {
        Answer(InProgress);
        Answer(InProgress);

        var page = Render<CurrentRunCard>();

        _clock.Advance(Interval - TimeSpan.FromSeconds(1));
        Assert.Single(_handler.Requests);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await UntilAsync(() => _handler.Requests.Count == 2);

        Assert.Equal("Scraper: NUC \u00b7 last claim 38 s ago", page.Find(".run-in-flight-seen").TextContent);
    }



    [Fact]
    public async Task Refresh_when_the_run_is_over_stops_asking()
    {
        Answer(InProgress);
        Answer(NoRun);

        var page = Render<CurrentRunCard>();

        _clock.Advance(Interval);
        await UntilAsync(() => page.FindAll(".run-in-flight").Count == 0);

        _clock.Advance(Interval * 4);
        await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        Assert.Equal(2, _handler.Requests.Count);
    }



    [Fact]
    public async Task Render_when_no_run_is_in_progress_never_asks_again()
    {
        Answer(NoRun);

        Render<CurrentRunCard>();

        _clock.Advance(Interval * 4);
        await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        Assert.Single(_handler.Requests);
    }



    [Fact]
    public async Task Dispose_when_the_page_is_left_stops_asking()
    {
        Answer(InProgress);

        var page = Render<CurrentRunCard>();
        page.Instance.Dispose();

        _clock.Advance(Interval * 2);
        await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        Assert.Single(_handler.Requests);
    }



    [Fact]
    public async Task Render_when_the_api_answers_a_problem_shows_its_detail_and_trace_and_retry_loads_again()
    {
        Answer(Forbidden);
        Answer(() => Problem("database.waking"));
        Answer(InProgress);

        var page = Render<CurrentRunCard>();

        Assert.Equal("You may not read runs.", page.Find(".run-in-flight-failure").TextContent);
        Assert.Contains("trace-1", page.Find(".run-in-flight-trace").TextContent, StringComparison.Ordinal);

        page
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), "Retry", StringComparison.Ordinal))
            .Click();

        // The client waits on the clock before it asks again, so the card says it is loading meanwhile.
        page.WaitForElement(".run-in-flight-loading");
        await UntilAsync(() =>
        {
            _clock.Advance(TimeSpan.FromSeconds(1));

            return page.FindAll(".run-in-flight-head").Count == 1;
        });

        Assert.Empty(page.FindAll(".run-in-flight-failure"));
    }



    [Fact]
    public void Render_when_the_api_answers_without_a_problem_shows_the_status()
    {
        Answer(() => new HttpResponseMessage(HttpStatusCode.BadGateway));

        var page = Render<CurrentRunCard>();

        Assert.Equal("The API answered 502.", page.Find(".run-in-flight-failure").TextContent);
        Assert.Empty(page.FindAll(".run-in-flight-trace"));
    }



    [Fact]
    public async Task Refresh_when_it_fails_shows_the_failure_and_stops_asking()
    {
        Answer(InProgress);
        Answer(Forbidden);

        var page = Render<CurrentRunCard>();

        _clock.Advance(Interval);
        await UntilAsync(() => page.FindAll(".run-in-flight-failure").Count == 1);

        _clock.Advance(Interval * 4);
        await Task.Delay(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        Assert.Equal(2, _handler.Requests.Count);
    }



    [Fact]
    public void Render_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        Answer(() => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        Assert.Equal(HttpStatusCode.Unauthorized, Assert.Throws<ApiCallException>(() => Render<CurrentRunCard>()).Status);
    }



    [Fact]
    public async Task Refresh_when_the_sign_in_is_over_leaves_it_to_the_layout()
    {
        var errors = new RecordingErrorBoundaryLogger();
        Services.Replace(ServiceDescriptor.Singleton<IErrorBoundaryLogger>(errors));
        Answer(InProgress);
        Answer(() => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var page = Render<ErrorBoundary>(parameters => parameters.AddChildContent<CurrentRunCard>());
        Assert.NotEmpty(page.FindAll(".run-in-flight"));

        _clock.Advance(Interval);
        await UntilAsync(() => errors.Logged.Count == 1);

        Assert.Equal(HttpStatusCode.Unauthorized, Assert.IsType<ApiCallException>(errors.Logged[0]).Status);
    }



    private void Answer(Func<HttpResponseMessage> answer)
    {
        _answers.Enqueue(answer);
    }



    private static async Task UntilAsync(Func<bool> done)
    {
        var turn = 0;
        while (!done())
        {
            turn++;
            Assert.True(turn <= 500, "The page never got there.");

            await Task.Delay(TimeSpan.FromMilliseconds(2), CancellationToken.None);
        }
    }



    private static HttpResponseMessage InProgress()
    {
        var search = new SearchProgressResponse(Guid.NewGuid(), "Jamaica, late April", "Alice Smith", SearchRunStage.Exploded, new WorkProgress(31, 34, 0), 99);

        return Json(Run([search]));
    }



    private static RunProgressResponse Run(IReadOnlyList<SearchProgressResponse> searches)
    {
        var now = TestClock.DefaultStart;

        return new RunProgressResponse
        (
            Guid.NewGuid(),
            "scheduled",
            now.AddMinutes(-26),
            "NUC",
            now.AddSeconds(-8),
            new WorkProgress(132, 212, 2),
            new WorkProgress(0, 38, 0),
            searches
        );
    }



    private static HttpResponseMessage Json(RunProgressResponse run)
    {
        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(run, ContractsJson.Default.RunProgressResponse));
    }



    private static HttpResponseMessage NoRun()
    {
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }



    private static HttpResponseMessage Problem(string code)
    {
        var problem = new ProblemResponse("https://example.com/errors", 503, "The API's own words.", code, "error", "trace-1");

        return RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }



    private static HttpResponseMessage Forbidden()
    {
        var problem = new ProblemResponse("https://example.com/errors#auth.forbidden", 403, "You may not read runs.", "auth.forbidden", "error", "trace-1");

        return RecordingHttpHandler.Json(HttpStatusCode.Forbidden, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
    }
}
