using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="RunMonitorClient"/>: each <see cref="Core.Runs.IRunMonitorService"/> call becomes the
/// operation it is bound to, signed in; a <c>204</c> from <c>getCurrentRun</c> is no run.
/// </summary>
public sealed class RunMonitorClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("60000000-0000-4000-8000-000000000006");



    [Fact]
    public async Task GetCurrentAsync_when_a_run_is_in_progress_reads_it()
    {
        var progress = new RunProgressResponse(Id, "Schedule", TestClock.DefaultStart, "worker-1", LastClaimUtc: null, new WorkProgress(1, 4, 0), new WorkProgress(0, 0, 0), Searches: []);
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(progress, ContractsJson.Default.RunProgressResponse)));
        using var http = handler.Client(Root);

        var read = await Client(http).GetCurrentAsync(CancellationToken.None);

        Assert.Equal((Id, "worker-1", progress.Lookups), (read!.Id, read.WorkerName, read.Lookups));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/runs/current"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetCurrentAsync_when_no_run_is_in_progress_answers_null()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        Assert.Null(await Client(http).GetCurrentAsync(CancellationToken.None));
    }



    [Fact]
    public async Task GetCurrentAsync_when_another_success_carries_no_record_throws()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, "null"));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<JsonException>(() => Client(http).GetCurrentAsync(CancellationToken.None));

        Assert.Equal("The API answered with an empty body.", failed.Message);
    }



    [Fact]
    public async Task GetCurrentAsync_when_the_API_refuses_throws_its_answer()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.Forbidden, """{"type":"t","status":403,"detail":"d","code":"auth.forbidden","severity":"Error","traceId":"x"}"""));
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Client(http).GetCurrentAsync(CancellationToken.None));

        Assert.Equal("auth.forbidden", failed.Problem!.Code);
    }



    [Fact]
    public async Task ListHistoryAsync_when_given_a_page_sends_it_and_reads_the_runs()
    {
        var run = new RunHistoryResponse(Id, "Schedule", TestClock.DefaultStart, ResumedUtc: null, default, 12, new WorkProgress(4, 4, 0), new WorkProgress(0, 0, 0), 2, 0, 1.5m, Note: null);
        var page = new Page<RunHistoryResponse>([run], NextCursor: null, PreviousCursor: null, FirstItemIndex: 0, TotalCount: 1);
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(page, ContractsJson.Default.PageRunHistoryResponse)));
        using var http = handler.Client(Root);

        var read = await Client(http).ListHistoryAsync(new PageRequest(Size: 20), CancellationToken.None);

        Assert.Equal(run, Assert.Single(read.Items));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/runs?size=20"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListHistoryAsync_when_the_page_is_missing_throws_before_sending()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("page", () => Client(http).ListHistoryAsync(null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Runs.IRunMonitorService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).RunMonitor;
    }
}
