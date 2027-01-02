using System.Net;
using System.Net.Http.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiTransport"/> sends again what <see cref="RetryPolicy"/> allows (ADR 0010 §7): a safe
/// call after any failure that may pass, any other call only when it never arrived.
/// </summary>
public sealed class ApiTransportRetryTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private const string Version = """{"buildVersion":"1.2.3","contractVersion":"v0","revision":1}""";

    private readonly WaitRecordingClock _clock = TestClock.Recording();

    private readonly FixedTokenProvider _tokens = new("token");



    [Fact]
    public async Task GetAsync_when_the_database_is_waking_sends_again_with_a_new_token_until_it_answers()
    {
        using var handler = Answers(Readiness("database.waking"), Readiness("database.unavailable"), Ok());
        using var http = handler.Client(Root);

        var version = await DriveAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: true, CancellationToken.None));

        Assert.Equal(1, version.Revision);
        Assert.Equal(3, handler.Requests.Count);
        Assert.Equal(3, _tokens.Requests);
    }



    [Fact]
    public async Task GetAsync_when_the_readiness_state_will_not_pass_soon_throws_at_once()
    {
        using var handler = Answers(Readiness("database.quota_exhausted"));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        Assert.Equal("database.quota_exhausted", failed.Problem!.Code);
        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task GetAsync_when_the_answer_was_dropped_or_timed_out_sends_again()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ResponseEnded)), Throws(new TaskCanceledException()), Ok());
        using var http = handler.Client(Root);

        await DriveAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        Assert.Equal(3, handler.Requests.Count);
    }



    [Fact]
    public async Task GetOrNoneAsync_when_the_answer_was_dropped_sends_again()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ResponseEnded)), () => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        var read = await DriveAsync(() => Transport(http).GetOrNoneAsync("runs/current", ContractsJson.Default.VersionResponse, CancellationToken.None));

        Assert.Null(read);
        Assert.Equal(2, handler.Requests.Count);
    }



    [Fact]
    public async Task SendAsync_when_a_create_may_have_arrived_does_not_send_it_again()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ResponseEnded)));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<HttpRequestException>(() => Create(http));

        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task SendOrNoneAsync_when_a_claim_may_have_arrived_does_not_send_it_again()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ResponseEnded)));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<HttpRequestException>(() => Transport(http).SendOrNoneAsync(HttpMethod.Post, "runs/7/requests/claim", body: null, ContractsJson.Default.VersionResponse, CancellationToken.None));

        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task SendAsync_when_a_create_timed_out_does_not_send_it_again()
    {
        using var handler = Answers(Throws(new TaskCanceledException()));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<TaskCanceledException>(() => Create(http));

        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task SendAsync_when_a_create_never_arrived_sends_it_again_with_its_body()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ConnectionError)), Readiness("database.waking"), Ok());
        using var http = handler.Client(Root);

        await DriveAsync(() => Create(http));

        Assert.Equal(3, handler.Requests.Count);
        Assert.All(handler.Requests, request => Assert.Equal("""{"name":"Spring"}""", request.Body));
    }



    [Fact]
    public async Task SendAsync_when_a_change_names_its_version_sends_it_again_after_a_dropped_answer()
    {
        using var handler = Answers(Throws(new HttpRequestException(HttpRequestError.ResponseEnded)), () => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await DriveAsync(() => Transport(http).SendAsync(HttpMethod.Delete, "searches/7", body: null, version: 3, CancellationToken.None));

        Assert.Equal(2, handler.Requests.Count);
    }



    [Fact]
    public async Task GetAsync_when_the_budget_is_spent_throws_the_last_answer_after_one_send_and_eight_repeats()
    {
        using var handler = Answers(Enumerable.Repeat(Readiness("database.waking"), 1 + RetryPolicy.MaxRetryCount).ToArray());
        using var http = handler.Client(Root);

        var settled = await SettledAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        var failed = Assert.IsType<ApiCallException>(Assert.IsType<AggregateException>(settled.Exception).InnerException);
        Assert.Equal("database.waking", Assert.IsType<ProblemResponse>(failed.Problem).Code);
        Assert.Equal(1 + RetryPolicy.MaxRetryCount, handler.Requests.Count);

        // The waits the transport asked the clock for, read as it asked: timing the gaps between sends
        // depends on how far the test moved the clock before the transport started each wait.
        Assert.Equal
        (
            new[] { 1, 2, 4, 8, 16, 20, 20, 20 }.Select(seconds => TimeSpan.FromSeconds(seconds)),
            _clock.Waits
        );
    }



    [Fact]
    public async Task GetAsync_when_the_caller_stops_during_a_wait_stops_and_sends_nothing_more()
    {
        // Stops half a second in: during the one-second wait after the first answer.
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(500), _clock);
        using var handler = new RecordingHttpHandler(_ => Readiness("database.waking")());
        using var http = handler.Client(Root);
        var settled = await SettledAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, stop.Token));

        Assert.True(settled.IsCanceled);
        Assert.Single(handler.Requests);
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "<html>Bad gateway</html>")]
    [InlineData(HttpStatusCode.GatewayTimeout, "<html>Gateway timeout</html>")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "<html>Service unavailable</html>")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "")]
    public async Task GetAsync_when_a_gateway_answers_for_the_API_sends_again_until_it_answers(HttpStatusCode status, string body)
    {
        using var handler = Answers(Gateway(status, body), Gateway(status, body), Ok());
        using var http = handler.Client(Root);

        var version = await DriveAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        Assert.Equal(1, version.Revision);
        Assert.Equal(3, handler.Requests.Count);
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GetAsync_when_a_gateway_answers_every_send_ends_ApiUnavailable_after_one_send_and_eight_repeats(HttpStatusCode status)
    {
        using var handler = new RecordingHttpHandler(_ => Gateway(status, "<html>gateway</html>")());
        using var http = handler.Client(Root);

        var settled = await SettledAsync(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        var failed = Assert.IsType<ApiCallException>(Assert.IsType<AggregateException>(settled.Exception).InnerException);
        Assert.Equal(status, failed.Status);
        Assert.Equal(1 + RetryPolicy.MaxRetryCount, handler.Requests.Count);
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(failed));
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SendAsync_when_a_gateway_answers_for_a_change_that_names_its_version_sends_it_again(HttpStatusCode status)
    {
        using var handler = Answers(Gateway(status, "<html>gateway</html>"), () => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await DriveAsync(() => Transport(http).SendAsync(HttpMethod.Delete, "searches/7", body: null, version: 3, CancellationToken.None));

        Assert.Equal(2, handler.Requests.Count);
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SendAsync_when_a_gateway_answers_for_digests_send_does_not_send_it_again_and_ends_ApiUnavailable(HttpStatusCode status)
    {
        using var handler = Answers(Gateway(status, "<html>gateway</html>"));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Transport(http).SendAsync(HttpMethod.Post, "runs/7/digests/send", body: null, version: null, ContractsJson.Default.VersionResponse, CancellationToken.None));

        Assert.Single(handler.Requests);
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(failed));
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.GatewayTimeout)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task SendOrNoneAsync_when_a_gateway_answers_for_a_claim_does_not_send_it_again_and_ends_ApiUnavailable(HttpStatusCode status)
    {
        using var handler = Answers(Gateway(status, "<html>gateway</html>"));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Transport(http).SendOrNoneAsync(HttpMethod.Post, "runs/7/requests/claim", body: null, ContractsJson.Default.VersionResponse, CancellationToken.None));

        Assert.Single(handler.Requests);
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(failed));
    }



    [Fact]
    public async Task GetAsync_when_the_API_answers_503_with_a_problem_it_does_not_know_throws_at_once_and_leaves_the_exit_code_to_the_tool()
    {
        using var handler = Answers(Readiness("something.else"));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Transport(http).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        Assert.Single(handler.Requests);
        Assert.Equal("something.else", failed.Problem!.Code);
        Assert.Null(ApiExitCodes.Of(failed));
    }



    private ApiTransport Transport(HttpClient http)
    {
        return new ApiTransport(http, _tokens, _clock);
    }



    private Task<VersionResponse> Create(HttpClient http)
    {
        return Transport(http).SendAsync(HttpMethod.Post, "searches", () => JsonContent.Create(new { name = "Spring" }), version: null, ContractsJson.Default.VersionResponse, CancellationToken.None);
    }



    /// <summary>
    /// Starts the call and moves the clock on until it is done, so each wait between sends passes.
    /// </summary>
    private async Task<T> DriveAsync<T>(Func<Task<T>> start)
    {
        var call = start();

        await _clock.AdvanceUntilCompletedAsync(call, RetryPolicy.MaxDelay);

        return await call;
    }



    private async Task DriveAsync(Func<Task> start)
    {
        await await SettledAsync(start);
    }



    /// <summary>
    /// Starts the call and moves the clock on until it is done, and gives it back done, without
    /// awaiting it: the test reads how it ended.
    /// </summary>
    /// <typeparam name="T">What the call answers.</typeparam>
    /// <param name="start">Starts the call.</param>
    /// <param name="step">How far the clock moves each turn; <see cref="RetryPolicy.MaxDelay"/> when not given.</param>
    private async Task<Task<T>> SettledAsync<T>(Func<Task<T>> start, TimeSpan? step = null)
    {
        var call = start();

        await _clock.AdvanceUntilCompletedAsync(call, step ?? RetryPolicy.MaxDelay);

        return call;
    }



    /// <summary>
    /// Starts the call and moves the clock on until it is done, and gives it back done, without
    /// awaiting it: the test reads how it ended.
    /// </summary>
    /// <param name="start">Starts the call.</param>
    /// <param name="step">How far the clock moves each turn; <see cref="RetryPolicy.MaxDelay"/> when not given.</param>
    private async Task<Task> SettledAsync(Func<Task> start, TimeSpan? step = null)
    {
        var call = start();

        await _clock.AdvanceUntilCompletedAsync(call, step ?? RetryPolicy.MaxDelay);

        return call;
    }



    private static RecordingHttpHandler Answers(params Func<HttpResponseMessage>[] answers)
    {
        var next = 0;

        return new RecordingHttpHandler(_ => answers[next++]());
    }



    private static Func<HttpResponseMessage> Throws(Exception failure)
    {
        return () => throw failure;
    }



    private static Func<HttpResponseMessage> Ok()
    {
        return () => RecordingHttpHandler.Json(HttpStatusCode.OK, Version);
    }



    private static Func<HttpResponseMessage> Gateway(HttpStatusCode status, string body)
    {
        return () => new HttpResponseMessage(status) { Content = new StringContent(body) };
    }



    private static Func<HttpResponseMessage> Readiness(string code)
    {
        return () => RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, $$"""{"type":"t","status":503,"detail":"d","code":"{{code}}","severity":"Warning","traceId":"x"}""");
    }
}
