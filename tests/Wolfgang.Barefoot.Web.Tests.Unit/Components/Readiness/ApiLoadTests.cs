using System.Net;
using System.Threading.Channels;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Readiness;

/// <summary>
/// <see cref="ApiLoad"/>: a page's calls to the API, with "Warming up" while the database resumes and
/// the used-up allowance page in place of the page (Barefoot#124, Barefoot#125). The clock is a fake
/// one, moved by the test, so no test waits.
/// </summary>
public sealed class ApiLoadTests : ShellContext
{
    private static readonly TimeSpan OneTick = TimeSpan.FromMilliseconds(1);

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private int _calls;



    public ApiLoadTests()
    {
        Services.AddSingleton<TimeProvider>(_clock);
    }



    [Fact]
    public void Render_when_the_calls_end_at_once_shows_the_page()
    {
        var load = RenderLoad(_ => Task.CompletedTask);

        Assert.Equal("The page", load.Find(".page").TextContent);
        Assert.Empty(load.FindAll("[role=status]"));
    }



    [Fact]
    public void Render_when_the_calls_take_less_than_the_grace_shows_nothing_yet()
    {
        var load = RenderLoad(_ => Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None));

        _clock.Advance(ApiLoad.Grace - OneTick);

        Assert.Empty(load.Markup.Trim());
    }



    [Fact]
    public void Render_when_the_calls_take_the_grace_shows_warming_up_with_the_time_waited()
    {
        var load = RenderLoad(_ => Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None));

        _clock.Advance(ApiLoad.Grace);

        load.WaitForAssertion(() => Assert.Equal("Warming up. Please wait…", load.Find("[role=status] h1").TextContent));
        Assert.StartsWith("Waited 2 seconds.", load.Find(".readiness-elapsed").TextContent, StringComparison.Ordinal);

        _clock.Advance(TimeSpan.FromSeconds(3));

        load.WaitForAssertion(() => Assert.StartsWith("Waited 5 seconds.", load.Find(".readiness-elapsed").TextContent, StringComparison.Ordinal));
    }



    [Fact]
    public void Render_when_the_calls_end_while_warming_up_opens_the_page_by_itself()
    {
        var calls = Channel.CreateUnbounded<bool>();
        var load = RenderLoad(_ => ReadOneAsync(calls.Reader));
        _clock.Advance(ApiLoad.Grace);
        load.WaitForAssertion(() => Assert.NotEmpty(load.FindAll("[role=status]")));

        calls.Writer.TryWrite(true);

        load.WaitForAssertion(() => Assert.Equal("The page", load.Find(".page").TextContent));
        Assert.Empty(load.FindAll("[role=status]"));
    }



    [Fact]
    public void Render_when_the_page_is_open_stops_counting_the_time_waited()
    {
        var calls = Channel.CreateUnbounded<bool>();
        var load = RenderLoad(_ => ReadOneAsync(calls.Reader));
        _clock.Advance(ApiLoad.Grace);
        calls.Writer.TryWrite(true);
        load.WaitForAssertion(() => Assert.NotEmpty(load.FindAll(".page")));
        var renders = load.RenderCount;

        _clock.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(renders, load.RenderCount);
    }



    [Fact]
    public void Render_when_the_database_is_waking_runs_the_calls_again_after_the_retry_interval()
    {
        var load = RenderLoad(_ => ++_calls == 1 ? Task.FromException(Answer(HttpStatusCode.ServiceUnavailable, "database.waking")) : Task.CompletedTask);

        _clock.Advance(ApiLoad.RetryInterval - OneTick);
        Assert.Equal(1, _calls);

        _clock.Advance(OneTick);

        load.WaitForAssertion(() => Assert.Equal("The page", load.Find(".page").TextContent));
        Assert.Equal(2, _calls);
    }



    [Fact]
    public async Task Dispose_when_the_page_is_left_cancels_the_calls()
    {
        var token = CancellationToken.None;
        RenderLoad
        (
            cancellationToken =>
            {
                token = cancellationToken;
                return Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None);
            }
        );

        await DisposeComponentsAsync();

        Assert.True(token.IsCancellationRequested);
    }



    [Fact]
    public void Render_when_the_allowance_is_used_up_names_the_reset_of_the_answer_in_UTC_and_local_time()
    {
        JSInterop
            .SetupModule(AllowanceUsedUp.Module)
            .Setup<string?>(AllowanceUsedUp.TimeZoneFunction)
            .SetResult("America/New_York");
        var resetsAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

        var load = RenderLoad(_ => Task.FromException(Answer(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted", resetsAt)));

        load.WaitForAssertion
        (
            () => Assert.Equal
            (
                "Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (7:00 PM 30 November, local time).",
                load.Find(".readiness-sentence").TextContent
            )
        );
        Assert.Empty(load.FindAll(".page"));
    }



    [Fact]
    public void Render_when_the_used_up_answer_names_no_reset_names_the_first_of_the_next_month()
    {
        var load = RenderLoad(_ => Task.FromException(Answer(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted")));

        load.WaitForAssertion
        (
            () => Assert.Equal
            (
                "Monthly free database allowance used up. The database is paused until 1 February 2026 00:00 UTC (12:00 AM 1 February, local time).",
                load.Find(".readiness-sentence").TextContent
            )
        );
    }



    [Fact]
    public void Retry_when_the_allowance_is_back_opens_the_page()
    {
        var load = RenderLoad(_ => ++_calls == 1 ? Task.FromException(Answer(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted")) : Task.CompletedTask);

        load.Find("fluent-button").Click();

        load.WaitForAssertion(() => Assert.Equal("The page", load.Find(".page").TextContent));
        Assert.Equal(2, _calls);
        Assert.Empty(load.FindAll("[role=alert]"));
    }



    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.missing_migration")]
    [InlineData(HttpStatusCode.InternalServerError, "database.waking")]
    [InlineData(HttpStatusCode.InternalServerError, "database.quota_exhausted")]
    public void Render_when_another_answer_fails_the_calls_leaves_it_to_the_page(HttpStatusCode status, string code)
    {
        var failure = Answer(status, code);

        var thrown = Assert.Throws<ApiCallException>(() => RenderLoad(_ => Task.FromException(failure)));

        Assert.Same(failure, thrown);
    }



    private static ApiCallException Answer(HttpStatusCode status, string code, DateTimeOffset? retryAt = null)
    {
        return new ApiCallException(status, new ProblemResponse("t", (int)status, "d", code, "Warning", "x"), retryAt);
    }



    private static async Task ReadOneAsync(ChannelReader<bool> reader)
    {
        _ = await reader.ReadAsync(CancellationToken.None).ConfigureAwait(false);
    }



    private IRenderedComponent<ApiLoad> RenderLoad(Func<CancellationToken, Task> calls)
    {
        return Render<ApiLoad>
        (
            parameters => parameters
                .Add(load => load.Load, calls)
                .AddChildContent("<p class=\"page\">The page</p>")
        );
    }
}
