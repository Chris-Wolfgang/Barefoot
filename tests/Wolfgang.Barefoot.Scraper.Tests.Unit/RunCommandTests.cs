using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <c>bf-scraper run [--resume]</c> (ADR 0003, ADR 0007, ADR 0019): it starts or resumes a run, claims
/// each lookup, does it on the site and reports it, then completes the searches and finishes the run.
/// </summary>
public sealed class RunCommandTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));

    private static readonly string Run = $"runs/{RunApi.RunId}";



    [Fact]
    public async Task RunAsync_when_the_build_has_no_site_says_so_and_exits_Failed_without_a_call()
    {
        using var api = new RunApi();

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal(RunCommand.NoSite + Environment.NewLine, run.Error);
        Assert.Empty(api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_every_lookup_is_done_reports_each_completes_every_search_finishes_and_exits_Ok()
    {
        using var api = new RunApi();
        api.Lookups.Enqueue(RunApi.Lookup(1));
        api.FlightSets.Enqueue(RunApi.FlightSet(1));
        var site = ScriptedLookupSite.FindingNothing();

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            [
                "GET version",
                "POST runs",
                $"POST {Run}/requests/claim",
                $"POST {Run}/requests/{RunApi.Lookup(1).RequestId}/result",
                $"POST {Run}/requests/claim",
                $"POST {Run}/flight-sets/claim",
                $"POST {Run}/flight-sets/{RunApi.FlightSet(1).FlightSetId}/result",
                $"POST {Run}/flight-sets/claim",
                $"POST {Run}/searches/{RunApi.SearchIds[0]}/complete",
                $"POST {Run}/searches/{RunApi.SearchIds[1]}/complete",
                $"POST {Run}/finish",
            ],
            api.Calls
        );
        Assert.Equal(RunApi.Lookup(1).Attempt, Assert.Single(api.RoomResults).Attempt);
        Assert.Equal(RunApi.FlightSet(1).Attempt, Assert.Single(api.FlightResults).Attempt);
        Assert.Equal([RunApi.Lookup(1)], site.RoomLookups);
        Assert.Contains(new LoggedLine(LogLevel.Information, "room lookup reported: found", null), run.Logged);
        Assert.Equal
        (
            $"run {RunApi.RunId}: Complete{Environment.NewLine}room lookups: 1 reported, 0 failed{Environment.NewLine}flight sets: 1 reported, 0 failed{Environment.NewLine}",
            run.Output
        );
    }



    [Fact]
    public async Task RunAsync_when_started_names_the_worker_as_the_trigger_and_on_every_claim()
    {
        using var api = new RunApi();

        await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal("""{"trigger":"bf-scraper on test"}""", Assert.Single(api.BodiesTo("/runs")));
        Assert.Equal("""{"worker":"bf-scraper on test"}""", Assert.Single(api.BodiesTo("/requests/claim")));
        Assert.Equal("""{"worker":"bf-scraper on test"}""", Assert.Single(api.BodiesTo("/flight-sets/claim")));
    }



    [Fact]
    public async Task RunAsync_when_asked_to_resume_goes_on_with_the_unfinished_run_and_starts_none()
    {
        using var api = new RunApi();
        api.Lookups.Enqueue(RunApi.Lookup(2));

        var run = await ScraperRun.StartAsync(["run", "--resume"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal("POST runs/resume", api.Calls[1]);
        Assert.DoesNotContain("POST runs", api.Calls);
        Assert.Equal(RunApi.Lookup(2).Attempt, Assert.Single(api.RoomResults).Attempt);
    }



    [Fact]
    public async Task RunAsync_when_asked_to_resume_and_no_run_is_unfinished_says_so_and_exits_Ok()
    {
        using var api = new RunApi { CanResume = false };

        var run = await ScraperRun.StartAsync(["run", "--resume"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(RunCommand.NothingToResume + Environment.NewLine, run.Output);
        Assert.Equal(["GET version", "POST runs/resume"], api.Calls);
    }



    [Theory]
    [InlineData(RunStatus.Incomplete, ExitCode.Partial)]
    [InlineData(RunStatus.Failed, ExitCode.Failed)]
    [InlineData(RunStatus.InProgress, ExitCode.Partial)]
    public async Task RunAsync_when_the_API_finishes_the_run_short_of_complete_exits_with_its_code(RunStatus finished, ExitCode expected)
    {
        using var api = new RunApi { Finished = finished };

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(expected, run.ExitCode);
        Assert.StartsWith($"run {RunApi.RunId}: {finished}", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_a_worker_is_already_on_the_run_logs_the_answer_and_exits_Failed()
    {
        using var api = new RunApi
        {
            Override = route => string.Equals(route, "runs", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.Conflict, "run.in_progress")
                : null,
        };

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.StartsWith("bf-scraper failed: ", Assert.Single(run.Logged, line => line.Level == LogLevel.Error).Message, StringComparison.Ordinal);
        Assert.Equal(["GET version", "POST runs"], api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_the_API_is_older_exits_VersionMismatch_before_starting_a_run()
    {
        using var api = new RunApi
        {
            Override = route => string.Equals(route, "version", StringComparison.Ordinal)
                ? RecordingHttpHandler.Json(HttpStatusCode.OK, """{"buildVersion":"1.0.0","contractVersion":"v0","revision":0}""")
                : null,
        };

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: ScriptedLookupSite.FindingNothing());

        Assert.Equal(ExitCode.VersionMismatch, run.ExitCode);
        Assert.Equal(["GET version"], api.Calls);
    }



    [Fact]
    public void Connect_when_given_the_address_makes_a_client_on_it()
    {
        using var http = Program.Connect(RunApi.Root);

        Assert.Equal(RunApi.Root, http.BaseAddress);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_says_what_the_verb_and_its_option_do_without_a_call()
    {
        using var api = new RunApi();

        var run = await ScraperRun.StartAsync(["run", "--help"], Configured, network: api.Network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("Ctrl+C stops after the current lookup", run.Output, StringComparison.Ordinal);
        Assert.Contains("Goes on with the last run that did not succeed", run.Output, StringComparison.Ordinal);
        Assert.Empty(api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_flight_sets_are_left_after_the_rooms_reports_a_failed_one_as_failed()
    {
        using var api = new RunApi();
        api.FlightSets.Enqueue(RunApi.FlightSet(1));
        var site = new ScriptedLookupSite
        (
            (lookup, _) => Task.FromResult(new RoomsResult(lookup.Attempt, [], Error: null)),
            (flightSet, _) => Task.FromResult(new FlightsResult(flightSet.Attempt, Options: null, "The list did not read."))
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal("The list did not read.", Assert.Single(api.FlightResults).Error);
        Assert.Contains(new LoggedLine(LogLevel.Information, "flight set reported: The list did not read.", null), run.Logged);
        Assert.EndsWith($"flight sets: 1 reported, 1 failed{Environment.NewLine}", run.Output, StringComparison.Ordinal);
    }
}
