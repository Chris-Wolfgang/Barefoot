using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// How <c>bf-scraper run</c> stops (Barefoot#87, Barefoot#79): the operator's stop ends the lookup in
/// hand, what was found is still reported, and the run is finished so that a resume claims only
/// what is left; a run the API says was ended elsewhere is left as it is.
/// </summary>
public sealed class RunStopTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));

    private static readonly string Run = $"runs/{RunApi.RunId}";



    [Fact]
    public async Task RunAsync_when_stopped_during_a_lookup_reports_nothing_for_it_finishes_without_completing_and_exits_Partial()
    {
        using var api = new RunApi { Finished = Contracts.Runs.RunStatus.Incomplete };
        api.Lookups.Enqueue(RunApi.Lookup(1));
        api.Lookups.Enqueue(RunApi.Lookup(2));
        using var stop = new CancellationTokenSource();
        var site = new ScriptedLookupSite
        (
            async (_, token) =>
            {
                await stop.CancelAsync();
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("The token did not reach the site.");
            },
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site, stop: stop.Token);

        Assert.Equal(ExitCode.Partial, run.ExitCode);
        Assert.Equal(["GET version", "POST runs", $"POST {Run}/requests/claim", $"POST {Run}/finish"], api.Calls);
        Assert.Single(site.RoomLookups);
        Assert.Contains(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith("Stopping after the current lookup.", StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_stopped_while_a_lookup_ends_reports_it_and_claims_nothing_more()
    {
        using var api = new RunApi { Finished = Contracts.Runs.RunStatus.Incomplete };
        api.Lookups.Enqueue(RunApi.Lookup(1));
        api.Lookups.Enqueue(RunApi.Lookup(2));
        api.FlightSets.Enqueue(RunApi.FlightSet(1));
        using var stop = new CancellationTokenSource();
        var site = new ScriptedLookupSite
        (
            async (lookup, _) =>
            {
                await stop.CancelAsync();
                return new RoomsResult(lookup.Attempt, [], Error: null);
            },
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site, stop: stop.Token);

        Assert.Equal(ExitCode.Partial, run.ExitCode);
        Assert.Equal
        (
            ["GET version", "POST runs", $"POST {Run}/requests/claim", $"POST {Run}/requests/{RunApi.Lookup(1).RequestId}/result", $"POST {Run}/finish"],
            api.Calls
        );
        Assert.StartsWith($"run {RunApi.RunId}: Incomplete", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_a_page_wait_times_out_retries_the_lookup_then_reports_it_as_failed()
    {
        using var api = new RunApi();
        api.Lookups.Enqueue(RunApi.Lookup(1));
        var site = new ScriptedLookupSite
        (
            (_, _) => throw new TimeoutException("The room list did not load."),
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(RunWorker.Retries + 1, site.RoomLookups.Count);
        Assert.Equal("TimeoutException: The room list did not load.", Assert.Single(api.RoomResults).Error);
        Assert.Contains($"room lookups: 1 reported, 1 failed{Environment.NewLine}", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_a_wait_is_cancelled_by_no_one_reports_it_as_a_failure_not_a_stop()
    {
        using var api = new RunApi();
        api.Lookups.Enqueue(RunApi.Lookup(1));
        var site = new ScriptedLookupSite
        (
            (_, _) => throw new OperationCanceledException("A wait gave up."),
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal("OperationCanceledException: A wait gave up.", Assert.Single(api.RoomResults).Error);
    }



    [Fact]
    public async Task RunAsync_when_a_claim_finds_the_run_ended_elsewhere_stops_without_finishing_and_exits_Partial()
    {
        using var api = new RunApi
        {
            Override = route => route.EndsWith("/requests/claim", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.Conflict, "run.not_in_progress")
                : null,
        };

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Partial, run.ExitCode);
        Assert.Equal(["GET version", "POST runs", $"POST {Run}/requests/claim"], api.Calls);
        Assert.StartsWith($"run {RunApi.RunId}: EndedByApi", run.Output, StringComparison.Ordinal);
        Assert.Contains(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith($"The run {RunApi.RunId} was ended elsewhere: ", StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_a_report_finds_the_run_ended_elsewhere_stops_without_finishing()
    {
        using var api = new RunApi
        {
            Override = route => route.EndsWith("/result", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.Conflict, "run.not_in_progress")
                : null,
        };
        api.Lookups.Enqueue(RunApi.Lookup(1));
        api.Lookups.Enqueue(RunApi.Lookup(2));

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Partial, run.ExitCode);
        Assert.Equal($"POST {Run}/requests/{RunApi.Lookup(1).RequestId}/result", api.Calls[^1]);
        Assert.Contains("room lookups: 0 reported, 0 failed", run.Output, StringComparison.Ordinal);
        Assert.Contains(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith($"The run {RunApi.RunId} was ended elsewhere: ", StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_a_result_is_for_an_attempt_the_API_no_longer_holds_warns_and_goes_on()
    {
        using var api = new RunApi
        {
            Override = route => route.EndsWith($"{RunApi.Lookup(1).RequestId}/result", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.Conflict, "run.attempt_superseded")
                : null,
        };
        api.Lookups.Enqueue(RunApi.Lookup(1));
        api.Lookups.Enqueue(RunApi.Lookup(2));

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(2, api.RoomResults.Count);
        Assert.Contains(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith("A room lookup was not stored: ", StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_a_search_still_has_work_waiting_warns_and_still_finishes_the_run()
    {
        using var api = new RunApi
        {
            Override = route => route.EndsWith($"{RunApi.SearchIds[0]}/complete", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.Conflict, "run.search_not_settled")
                : null,
        };

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal([$"POST {Run}/searches/{RunApi.SearchIds[1]}/complete", $"POST {Run}/finish"], api.Calls.TakeLast(2));
        Assert.Contains(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith($"The search {RunApi.SearchIds[0]} was not completed: ", StringComparison.Ordinal));
    }



    [Theory]
    [InlineData("/requests/claim")]
    [InlineData("/result")]
    [InlineData("/complete")]
    public async Task RunAsync_when_a_call_fails_for_another_reason_leaves_it_to_the_host_and_exits_Failed(string failing)
    {
        using var api = new RunApi
        {
            Override = route => route.EndsWith(failing, StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.NotFound, "run.not_found")
                : null,
        };
        api.Lookups.Enqueue(RunApi.Lookup(1));

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.EndsWith(failing, api.Calls[^1], StringComparison.Ordinal);
    }
}
