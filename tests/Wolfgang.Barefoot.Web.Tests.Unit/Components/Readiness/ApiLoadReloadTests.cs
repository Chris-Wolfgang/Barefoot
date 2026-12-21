using System.Net;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Components.Readiness;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.Readiness;

/// <summary>
/// <see cref="ApiLoad"/> for a page that loads more than once: its page shown while it loads, the newest
/// run winning, and the page for a database that cannot be reached (Barefoot#124).
/// </summary>
public sealed class ApiLoadReloadTests : ShellContext
{
    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly Queue<Func<CancellationToken, Task>> _runs = new();



    public ApiLoadReloadTests()
    {
        Services.AddSingleton<TimeProvider>(_clock);
    }



    [Fact]
    public void Render_when_the_database_is_unavailable_shows_what_the_API_said_in_place_of_the_page()
    {
        _runs.Enqueue(_ => Task.FromException(Answer("database.unavailable")));

        var load = RenderLoad();

        Assert.Equal("Can't reach the database", load.Find("[role=alert] h1").TextContent);
        Assert.Equal("The API's own words.", load.Find(".readiness-detail").TextContent);
        Assert.Equal("Trace id: trace-1", load.Find(".readiness-trace").TextContent);
        Assert.Empty(load.FindAll(".page"));
    }



    [Theory]
    [InlineData("database.unavailable")]
    [InlineData("database.quota_exhausted")]
    public async Task Render_when_the_state_does_not_pass_by_itself_asks_nothing_more_until_retry(string code)
    {
        _runs.Enqueue(_ => Task.FromException(Answer(code)));
        _runs.Enqueue(_ => Task.CompletedTask);
        var load = RenderLoad();

        _clock.Advance(ApiLoad.RetryInterval);
        await FlushAsync(load);

        Assert.Single(_runs);
        Assert.NotEmpty(load.FindAll("[role=alert]"));
    }



    [Fact]
    public void Retry_when_the_database_answers_again_opens_the_page()
    {
        _runs.Enqueue(_ => Task.FromException(Answer("database.unavailable")));
        _runs.Enqueue(_ => Task.CompletedTask);
        var load = RenderLoad();

        load.Find("fluent-button").Click();

        Assert.NotEmpty(load.FindAll(".page"));
        Assert.Empty(load.FindAll("[role=alert]"));
    }



    [Fact]
    public void Render_when_the_page_is_shown_while_loading_gives_way_to_warming_up_after_the_grace()
    {
        _runs.Enqueue(Unending);
        var load = RenderLoad(showsPageWhileLoading: true);

        _clock.Advance(ApiLoad.Grace - TimeSpan.FromMilliseconds(1));

        Assert.NotEmpty(load.FindAll(".page"));

        _clock.Advance(TimeSpan.FromMilliseconds(1));

        load.WaitForAssertion(() => Assert.NotEmpty(load.FindAll(".readiness-warming-up")));
        Assert.Empty(load.FindAll(".page"));
    }



    [Fact]
    public async Task ReloadAsync_when_the_page_is_open_runs_the_calls_again_and_opens_it_after()
    {
        _runs.Enqueue(_ => Task.CompletedTask);
        _runs.Enqueue(Unending);
        _runs.Enqueue(_ => Task.CompletedTask);
        var load = RenderLoad();
        Assert.NotEmpty(load.FindAll(".page"));

        var pending = load.InvokeAsync(load.Instance.ReloadAsync);

        Assert.Empty(load.FindAll(".page"));

        await load.InvokeAsync(load.Instance.ReloadAsync);

        Assert.NotEmpty(load.FindAll(".page"));
        await pending;
    }



    [Fact]
    public async Task ReloadAsync_when_the_run_before_ends_late_does_not_open_the_page_for_it()
    {
        _runs.Enqueue(token => EndsWhenCancelledAsync(token, late: null));
        _runs.Enqueue(Unending);
        var load = RenderLoad();

        _ = load.InvokeAsync(load.Instance.ReloadAsync);
        await FlushAsync(load);

        Assert.Empty(_runs);
        Assert.Empty(load.FindAll(".page"));
    }



    [Theory]
    [InlineData("database.unavailable")]
    [InlineData("database.quota_exhausted")]
    public async Task ReloadAsync_when_the_run_before_is_answered_late_does_not_show_its_state(string code)
    {
        _runs.Enqueue(token => EndsWhenCancelledAsync(token, Answer(code)));
        _runs.Enqueue(_ => Task.CompletedTask);
        var load = RenderLoad();

        await load.InvokeAsync(load.Instance.ReloadAsync);
        await FlushAsync(load);

        Assert.NotEmpty(load.FindAll(".page"));
        Assert.Empty(load.FindAll("[role=alert]"));
    }



    [Fact]
    public async Task Render_when_the_calls_are_cancelled_by_something_else_does_not_open_the_page()
    {
        _runs.Enqueue(_ => Task.CompletedTask);
        _runs.Enqueue(_ => Task.FromException(new OperationCanceledException()));
        var load = RenderLoad();

        await Assert.ThrowsAsync<OperationCanceledException>(() => load.InvokeAsync(load.Instance.ReloadAsync));

        Assert.Empty(load.FindAll(".page"));
    }



    [Theory]
    [InlineData("database.waking", true)]
    [InlineData("database.quota_exhausted", true)]
    [InlineData("database.unavailable", true)]
    [InlineData("database.missing_migration", false)]
    [InlineData("database.newer_schema", false)]
    public void Handles_when_asked_of_a_readiness_answer_names_the_states_shown_here(string code, bool handled)
    {
        Assert.Equal(handled, ApiLoad.Handles(Answer(code)));
    }



    [Fact]
    public void Handles_when_there_is_no_answer_refuses()
    {
        Assert.Throws<ArgumentNullException>(() => ApiLoad.Handles(null!));
    }



    private static ApiCallException Answer(string code)
    {
        return new ApiCallException(HttpStatusCode.ServiceUnavailable, new ProblemResponse("t", 503, "The API's own words.", code, "Error", "trace-1"));
    }



    private static Task Unending(CancellationToken cancellationToken)
    {
        return Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
    }



    /// <summary>Calls that end only once they are cancelled, as if their answer had already arrived: well, or with <paramref name="late"/>.</summary>
    /// <exception cref="ApiCallException"><paramref name="late"/>, when it is given.</exception>
    private static async Task EndsWhenCancelledAsync(CancellationToken cancellationToken, ApiCallException? late)
    {
        await Task
            .Delay(Timeout.InfiniteTimeSpan, cancellationToken)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);

        if (late is not null)
        {
            throw late;
        }
    }



    /// <summary>Lets the renderer finish what is queued on it.</summary>
    private static async Task FlushAsync(IRenderedComponent<ApiLoad> load)
    {
        for (var turn = 0; turn < 5; turn++)
        {
            await load.InvokeAsync(() => { });
        }
    }



    private IRenderedComponent<ApiLoad> RenderLoad(bool showsPageWhileLoading = false)
    {
        return Render<ApiLoad>
        (
            parameters => parameters
                .Add(load => load.Load, token => _runs.Dequeue()(token))
                .Add(load => load.ShowsPageWhileLoading, showsPageWhileLoading)
                .AddChildContent("<p class=\"page\">The page</p>")
        );
    }
}
