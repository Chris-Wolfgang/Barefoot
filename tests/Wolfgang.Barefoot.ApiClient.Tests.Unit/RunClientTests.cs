using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="RunClient"/>: each <see cref="Core.Runs.IRunService"/> call becomes the operation it is
/// bound to, signed in; a <c>204</c> from a claim is no work, and <c>run.nothing_to_resume</c> is no run.
/// </summary>
public sealed class RunClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid RunId = Guid.Parse("11000000-0000-4000-8000-000000000011");

    private static readonly Guid Item = Guid.Parse("12000000-0000-4000-8000-000000000012");

    private static readonly Guid Attempt = Guid.Parse("13000000-0000-4000-8000-000000000013");

    private static readonly RunResponse Run = new(RunId, default, [Item], new WorkerSettings(500, 250));

    private static readonly string RunAnswer = JsonSerializer.Serialize(Run, ContractsJson.Default.RunResponse);



    [Fact]
    public async Task StartAsync_when_called_posts_the_trigger()
    {
        using var handler = Answering(HttpStatusCode.Created, RunAnswer);
        using var http = handler.Client(Root);

        var started = await Client(http).StartAsync(new StartRunRequest("Manual"), CancellationToken.None);

        Assert.Equal(RunId, started.Id);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/runs"), "Bearer token", IfMatch: null, """{"trigger":"Manual"}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ResumeAsync_when_a_run_is_unfinished_reads_it()
    {
        using var handler = Answering(HttpStatusCode.OK, RunAnswer);
        using var http = handler.Client(Root);

        var resumed = await Client(http).ResumeAsync(CancellationToken.None);

        Assert.Equal(RunId, resumed!.Id);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/runs/resume"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ResumeAsync_when_nothing_is_unfinished_answers_null()
    {
        using var handler = Answering(HttpStatusCode.NotFound, Problem(404, "run.nothing_to_resume"));
        using var http = handler.Client(Root);

        Assert.Null(await Client(http).ResumeAsync(CancellationToken.None));
    }



    [Theory]
    [InlineData(HttpStatusCode.NotFound, "run.not_found")]
    [InlineData(HttpStatusCode.Conflict, "run.already_running")]
    public async Task ResumeAsync_when_the_API_answers_another_failure_throws_it(HttpStatusCode status, string code)
    {
        using var handler = Answering(status, Problem((int)status, code));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Client(http).ResumeAsync(CancellationToken.None));

        Assert.Equal(code, failed.Problem!.Code);
    }



    [Fact]
    public async Task ResumeAsync_when_the_failure_has_no_problem_throws_it()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Client(http).ResumeAsync(CancellationToken.None));

        Assert.Null(failed.Problem);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_work_is_left_posts_the_worker_and_reads_the_claim()
    {
        var claimed = new ClaimedLookup(Item, Attempt, TestClock.DefaultStart, "SRB", new DateOnly(2027, 3, 6), new DateOnly(2027, 3, 13), 2, 0, 0);
        using var handler = Answering(HttpStatusCode.OK, JsonSerializer.Serialize(claimed, ContractsJson.Default.ClaimedLookup));
        using var http = handler.Client(Root);

        Assert.Equal(claimed, await Client(http).ClaimLookupAsync(RunId, new ClaimRequest("worker-1"), CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/requests/claim"), "Bearer token", IfMatch: null, """{"worker":"worker-1"}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Claims_when_no_work_is_left_answer_null()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);
        var client = Client(http);

        Assert.Null(await client.ClaimLookupAsync(RunId, new ClaimRequest("worker-1"), CancellationToken.None));
        Assert.Null(await client.ClaimFlightSetAsync(RunId, new ClaimRequest("worker-1"), CancellationToken.None));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_work_is_left_posts_the_worker_and_reads_the_claim()
    {
        var claimed = new ClaimedFlightSet(Item, Attempt, TestClock.DefaultStart, "SRB", "PHL", "MBJ", new DateOnly(2027, 3, 6), new DateOnly(2027, 3, 13), default, 2, 0, 0);
        using var handler = Answering(HttpStatusCode.OK, JsonSerializer.Serialize(claimed, ContractsJson.Default.ClaimedFlightSet));
        using var http = handler.Client(Root);

        Assert.Equal(claimed, await Client(http).ClaimFlightSetAsync(RunId, new ClaimRequest("worker-1"), CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/flight-sets/claim"), "Bearer token", IfMatch: null, """{"worker":"worker-1"}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_called_posts_the_result_to_the_requests_route()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).ReportRoomsAsync(RunId, Item, new RoomsResult(Attempt, Rooms: null, "timed out"), CancellationToken.None);

        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/requests/{Item}/result"), "Bearer token", IfMatch: null, $$"""{"attempt":"{{Attempt}}","rooms":null,"error":"timed out","notAvailable":null}"""),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ReportFlightsAsync_when_called_posts_the_result_to_the_flight_sets_route()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).ReportFlightsAsync(RunId, Item, new FlightsResult(Attempt, Options: null, Error: null, "sold out"), CancellationToken.None);

        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/flight-sets/{Item}/result"), "Bearer token", IfMatch: null, $$"""{"attempt":"{{Attempt}}","options":null,"error":null,"notAvailable":"sold out"}"""),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task CompleteSearchAsync_when_called_posts_to_the_searchs_route_and_reads_the_outcome()
    {
        using var handler = Answering(HttpStatusCode.OK, $$"""{"searchId":"{{Item}}","outcome":"{{default(RunStatus)}}"}""");
        using var http = handler.Client(Root);

        var outcome = await Client(http).CompleteSearchAsync(RunId, Item, CancellationToken.None);

        Assert.Equal(new SearchRunResponse(Item, default), outcome);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/searches/{Item}/complete"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task AbortAsync_when_called_posts_the_reason()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).AbortAsync(RunId, new AbortRunRequest("site down"), CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/abort"), "Bearer token", IfMatch: null, """{"reason":"site down"}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task FinishAsync_when_called_posts_to_the_finish_route()
    {
        using var handler = Answering(HttpStatusCode.OK, RunAnswer);
        using var http = handler.Client(Root);

        Assert.Equal(RunId, (await Client(http).FinishAsync(RunId, CancellationToken.None)).Id);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{RunId}/finish"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Calls_when_a_required_value_is_missing_throw_before_sending()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.StartAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.ClaimLookupAsync(RunId, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.ClaimFlightSetAsync(RunId, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("result", () => client.ReportRoomsAsync(RunId, Item, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("result", () => client.ReportFlightsAsync(RunId, Item, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.AbortAsync(RunId, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Runs.IRunService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Runs;
    }



    private static RecordingHttpHandler Answering(HttpStatusCode status, string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(status, json));
    }



    private static string Problem(int status, string code)
    {
        return $$"""{"type":"t","status":{{status}},"detail":"d","code":"{{code}}","severity":"Error","traceId":"x"}""";
    }
}
