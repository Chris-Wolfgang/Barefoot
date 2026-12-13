using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ResultClient"/>: each <see cref="IResultService"/> call becomes the operation it is
/// bound to, signed in.
/// </summary>
public sealed class ResultClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("50000000-0000-4000-8000-000000000005");



    [Fact]
    public async Task ListRunsAsync_when_given_a_page_reads_the_runs_of_the_search()
    {
        var runs = new Page<ResultRunResponse>([new ResultRunResponse(Id, TestClock.DefaultStart, RunStatus.Complete)], "n", null, 0, 1);
        using var handler = Answering(JsonSerializer.Serialize(runs, ContractsJson.Default.PageResultRunResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).ListRunsAsync(Id, new PageRequest(Size: 5), CancellationToken.None);

        Assert.Equal(Id, Assert.Single(read.Items).SearchRunId);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/searches/{Id}/runs?size=5"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetSummaryAsync_when_called_reads_the_summary_of_the_run()
    {
        var summary = new ResultSummaryResponse(3, 9, 1234.5m, null, null, null, ["Example Bay"]);
        using var handler = Answering(JsonSerializer.Serialize(summary, ContractsJson.Default.ResultSummaryResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).GetSummaryAsync(Id, CancellationToken.None);

        Assert.Equal((3, 9, 1234.5m), (read.MatchCount, read.FoundCount, read.CheapestRoomAmount));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/results/{Id}/summary"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListAsync_when_given_every_value_sends_the_scope_as_its_number()
    {
        var rows = new Page<ResultRowResponse>([], null, null, 0, 0);
        using var handler = Answering(JsonSerializer.Serialize(rows, ContractsJson.Default.PageResultRowResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).ListAsync(Id, ResultScope.Everything, "bay", new PageRequest(Size: 10), CancellationToken.None);

        Assert.Empty(read.Items);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/results/{Id}?scope={(int)ResultScope.Everything}&find=bay&size=10"), "Bearer token"),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListAsync_when_no_text_is_given_leaves_find_out()
    {
        using var handler = Answering(JsonSerializer.Serialize(new Page<ResultRowResponse>([], null, null, 0, 0), ContractsJson.Default.PageResultRowResponse));
        using var http = handler.Client(Root);

        await Client(http).ListAsync(Id, ResultScope.MatchingFilters, find: null, new PageRequest(), CancellationToken.None);

        Assert.Equal(new Uri(Root, $"api/v0/results/{Id}?scope={(int)ResultScope.MatchingFilters}"), Assert.Single(handler.Requests).Uri);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_given_a_page_reads_the_round_trips_of_the_set()
    {
        using var handler = Answering(JsonSerializer.Serialize(new Page<FlightOptionResponse>([], null, null, 0, 0), ContractsJson.Default.PageFlightOptionResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).ListFlightOptionsAsync(Id, new PageRequest(Size: 3), CancellationToken.None);

        Assert.Empty(read.Items);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/flight-sets/{Id}/options?size=3"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListRunsAsync_when_given_no_page_throws()
    {
        using var handler = Answering("{}");
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("page", () => Client(http).ListRunsAsync(Id, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => Client(http).ListAsync(Id, ResultScope.Everything, null, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => Client(http).ListFlightOptionsAsync(Id, null!, CancellationToken.None));
    }



    private static IResultService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Results;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
