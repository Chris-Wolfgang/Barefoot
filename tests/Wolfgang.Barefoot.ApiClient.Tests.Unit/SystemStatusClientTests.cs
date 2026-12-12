using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="SystemStatusClient"/>: each <see cref="Core.SystemStatus.ISystemStatusService"/> call
/// becomes the operation it is bound to, signed in.
/// </summary>
public sealed class SystemStatusClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task GetDashboardAsync_when_called_reads_the_dashboard()
    {
        var dashboard = new SystemDashboardResponse
        (
            LastRun: null,
            new BudgetResponse(DatabaseStatus.Online, 12, DatabaseAllowanceResetsOn: null, StorageUsedBytes: null, StorageLimitBytes: null, ComputeUsedPercent: null, ComputeAsOfUtc: null),
            MonthSentDigestCount: 5,
            MonthFailedDigestCount: 1,
            WorkerName: "worker-1",
            WorkerLastSeenUtc: TestClock.DefaultStart,
            UserCount: 3,
            ActiveUserCount: 2,
            ActiveSearchCount: 4,
            NeedsAttention: []
        );
        using var handler = Answering(JsonSerializer.Serialize(dashboard, ContractsJson.Default.SystemDashboardResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).GetDashboardAsync(CancellationToken.None);

        Assert.Equal((dashboard.Budget, 5, 1, "worker-1", 4), (read.Budget, read.MonthSentDigestCount, read.MonthFailedDigestCount, read.WorkerName, read.ActiveSearchCount));
        Assert.Empty(read.NeedsAttention);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/system/dashboard"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetRunningAsync_when_called_reads_what_is_running()
    {
        var running = new RunningResponse("1.2.3", "v0", 1, "0007_Init", SchemaUpToDate: true, "worker-1", "1.2.3", TestClock.DefaultStart);
        using var handler = Answering(JsonSerializer.Serialize(running, ContractsJson.Default.RunningResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).GetRunningAsync(CancellationToken.None);

        Assert.Equal(running, read);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/system/running"), "Bearer token"), Assert.Single(handler.Requests));
    }



    private static Core.SystemStatus.ISystemStatusService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).SystemStatus;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
