using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiTransport"/>: the route prefix, the bearer token of a signed-in call, and what an
/// answer that is not a success becomes.
/// </summary>
public sealed class ApiTransportTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private const string Problem = """{"type":"https://barefoot.example/errors/search.not_found","status":404,"detail":"There is no search 7.","code":"search.not_found","severity":"Error","traceId":"00-abc-01"}""";



    [Fact]
    public async Task GetAsync_when_the_operation_needs_a_caller_sends_the_token_as_a_bearer()
    {
        var tokens = new FixedTokenProvider("the-token");
        using var handler = Answering(HttpStatusCode.OK, """{"buildVersion":"1.2.3","contractVersion":"v0","revision":1}""");
        using var http = handler.Client(Root);

        await new ApiTransport(http, tokens, TestClock.Create()).GetAsync("searches/7", ContractsJson.Default.VersionResponse, signedIn: true, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/searches/7"), "Bearer the-token"), Assert.Single(handler.Requests));
        Assert.Equal(1, tokens.Requests);
    }



    [Fact]
    public async Task GetAsync_when_the_API_answers_with_a_problem_throws_it_with_its_status_and_code()
    {
        using var handler = Answering(HttpStatusCode.NotFound, Problem);
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => new ApiTransport(http, new FixedTokenProvider("token"), TestClock.Create()).GetAsync("searches/7", ContractsJson.Default.VersionResponse, signedIn: true, CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failed.Status);
        Assert.Equal(new ProblemResponse("https://barefoot.example/errors/search.not_found", 404, "There is no search 7.", "search.not_found", "Error", "00-abc-01"), failed.Problem);
        Assert.Equal("The API answered 404 (search.not_found): There is no search 7.", failed.Message);
    }



    [Fact]
    public async Task GetAsync_when_something_before_the_API_answers_with_no_problem_throws_the_status_alone()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("<html>Bad gateway</html>") });
        using var http = handler.Client(Root);

        var clock = TestClock.Create();

        // A gateway answer is sent again until the budget is spent (#914); the clock moves each wait on.
        var call = new ApiTransport(http, new FixedTokenProvider("token"), clock).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None);
        await clock.AdvanceUntilCompletedAsync(call, RetryPolicy.MaxDelay);
        var failed = await Assert.ThrowsAsync<ApiCallException>(() => call);

        Assert.Equal(HttpStatusCode.BadGateway, failed.Status);
        Assert.Null(failed.Problem);
        Assert.Equal("The API answered 502.", failed.Message);
    }



    [Fact]
    public async Task GetAsync_when_a_success_carries_no_record_throws()
    {
        using var handler = Answering(HttpStatusCode.OK, "null");
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<JsonException>(() => new ApiTransport(http, new FixedTokenProvider("token"), TestClock.Create()).GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None));

        Assert.Equal("The API answered with an empty body.", failed.Message);
    }



    private static RecordingHttpHandler Answering(HttpStatusCode status, string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(status, json));
    }
}
