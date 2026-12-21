using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// The breaker of <c>bf-scraper run</c> (Barefoot#78): lookups that fail on the site in a row stop
/// the run with <c>abort</c> and exit 3; the rest waits for a resume. A claim that cannot be typed
/// into the site says nothing about the site.
/// </summary>
public sealed class RunBreakerTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));

    private static readonly string Run = $"runs/{RunApi.RunId}";



    [Fact]
    public async Task RunAsync_when_lookups_fail_in_a_row_to_the_limit_aborts_the_run_with_the_last_error_and_exits_BreakerTripped()
    {
        using var api = new RunApi();
        for (var number = 1; number <= RunWorker.FailuresToTrip + 1; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number));
        }

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: Failing());

        Assert.Equal(ExitCode.BreakerTripped, run.ExitCode);
        Assert.Equal(RunWorker.FailuresToTrip, api.RoomResults.Count);
        Assert.Equal($"POST {Run}/abort", api.Calls[^1]);
        Assert.DoesNotContain($"POST {Run}/finish", api.Calls);
        Assert.Equal
        (
            new Contracts.Runs.AbortRunRequest("10 lookups in a row failed on the site. The last: The cards did not read."),
            JsonSerializer.Deserialize(Assert.Single(api.BodiesTo("/abort")), ContractsJson.Default.AbortRunRequest)
        );
        Assert.StartsWith($"run {RunApi.RunId}: Tripped", run.Output, StringComparison.Ordinal);
        Assert.Contains
        (
            new LoggedLine(LogLevel.Warning, "The breaker tripped: 10 lookups in a row failed on the site. The last: The cards did not read.", null),
            run.Logged
        );
    }



    [Fact]
    public async Task RunAsync_when_the_site_throws_on_every_try_to_the_limit_trips_the_breaker()
    {
        using var api = new RunApi();
        for (var number = 1; number <= RunWorker.FailuresToTrip; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number));
        }

        var site = new ScriptedLookupSite
        (
            (_, _) => throw new TimeoutException("The room list did not load."),
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.BreakerTripped, run.ExitCode);
        Assert.Equal(RunWorker.FailuresToTrip * (RunWorker.Retries + 1), site.RoomLookups.Count);
    }



    [Fact]
    public async Task RunAsync_when_a_lookup_succeeds_between_failures_counts_again_from_none()
    {
        using var api = new RunApi();
        for (var number = 1; number <= (2 * RunWorker.FailuresToTrip) - 1; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number));
        }

        var success = RunApi.Lookup(RunWorker.FailuresToTrip).Attempt;
        var site = new ScriptedLookupSite
        (
            (lookup, _) => Task.FromResult
            (
                lookup.Attempt == success
                    ? new RoomsResult(lookup.Attempt, Rooms: null, Error: null, "Not offered.")
                    : new RoomsResult(lookup.Attempt, Rooms: null, "The cards did not read.")
            ),
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal((2 * RunWorker.FailuresToTrip) - 1, api.RoomResults.Count);
        Assert.Contains($"room lookups: {(2 * RunWorker.FailuresToTrip) - 1} reported, {(2 * RunWorker.FailuresToTrip) - 2} failed", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_claims_cannot_be_typed_reports_their_errors_without_the_site_or_the_breaker()
    {
        using var api = new RunApi();
        for (var number = 1; number <= RunWorker.FailuresToTrip; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number, resortCode: "a b"));
        }

        var site = Failing();

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Empty(site.RoomLookups);
        Assert.All(api.RoomResults, result => Assert.Equal("The resort code is not capital letters and digits.", result.Error));
        Assert.Contains($"room lookups: {RunWorker.FailuresToTrip} reported, {RunWorker.FailuresToTrip} failed", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_the_last_failure_trips_the_breaker_does_not_claim_the_flight_sets()
    {
        using var api = new RunApi();
        api.FlightSets.Enqueue(RunApi.FlightSet(1));
        for (var number = 1; number <= RunWorker.FailuresToTrip; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number));
        }

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: Failing());

        Assert.Equal(ExitCode.BreakerTripped, run.ExitCode);
        Assert.DoesNotContain($"POST {Run}/flight-sets/claim", api.Calls);
    }



    private static ScriptedLookupSite Failing()
    {
        return new ScriptedLookupSite
        (
            (lookup, _) => Task.FromResult(new RoomsResult(lookup.Attempt, Rooms: null, "The cards did not read.")),
            (_, _) => throw new InvalidOperationException("No flight set was expected.")
        );
    }
}
