using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="DashboardClient"/>: each <see cref="Core.Dashboard.IDashboardService"/> call becomes the
/// operation it is bound to, signed in.
/// </summary>
public sealed class DashboardClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task GetAsync_when_called_reads_the_dashboard()
    {
        var dashboard = new DashboardResponse(3, TestClock.DefaultStart, NextRunUtc: null, LastDigestUtc: null, MoversSinceUtc: null, Movers: [], LatestDigest: null);
        using var handler = Answering(JsonSerializer.Serialize(dashboard, ContractsJson.Default.DashboardResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).GetAsync(CancellationToken.None);

        Assert.Equal((3, (DateTimeOffset?)TestClock.DefaultStart), (read.ActiveSearchCount, read.LastSearchedUtc));
        Assert.Empty(read.Movers);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/dashboard"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_called_reads_each_searchs_latest_result()
    {
        var recent = new RecentResultResponse
        (
            Guid.Parse("50000000-0000-4000-8000-000000000005"),
            "Spring",
            NightCount: 7,
            AdultCount: 2,
            ChildCount: 0,
            InfantCount: 0,
            IncludeFlights: false,
            SearchRunId: null,
            TestClock.DefaultStart,
            DurationMinutes: 12,
            default,
            DoneLookupCount: 4,
            LookupCount: 4,
            FailedLookupCount: 0,
            Note: null,
            CheapestTotalAmount: 4321.5m,
            ChangeAmount: -100m,
            DigestSentUtc: null
        );
        using var handler = Answering("[" + JsonSerializer.Serialize(recent, ContractsJson.Default.RecentResultResponse) + "]");
        using var http = handler.Client(Root);

        var read = await Client(http).ListRecentResultsAsync(CancellationToken.None);

        Assert.Equal(recent, Assert.Single(read));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/dashboard/recent-results"), "Bearer token"), Assert.Single(handler.Requests));
    }



    private static Core.Dashboard.IDashboardService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Dashboard;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
