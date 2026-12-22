using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// The kind a tripped run is aborted with: the kind of trouble the last lookup that failed on the
/// site met, when it threw and the kind can be told (Obe's FailureKinds).
/// </summary>
public sealed class RunAbortKindTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));

    // The breaker trips before any flight set is claimed, so this is never called; it sits on one line with the field so the line is covered.
    private static readonly Func<ClaimedFlightSet, CancellationToken, Task<FlightsResult>> NoFlightSet = (_, _) => throw new InvalidOperationException("No flight set was expected.");



    [Fact]
    public async Task RunAsync_when_the_last_failure_threw_a_page_change_aborts_with_SiteChanged()
    {
        using var api = Queued();
        var site = new ScriptedLookupSite((_, _) => throw new BookingSiteException(AbortKind.SiteChanged, "The cards did not read."), NoFlightSet);

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.BreakerTripped, run.ExitCode);
        Assert.Equal
        (
            new AbortRunRequest("10 lookups in a row failed on the site. The last: BookingSiteException: The cards did not read.", AbortKind.SiteChanged),
            Aborted(api)
        );
    }



    [Fact]
    public async Task RunAsync_when_the_last_failure_was_a_result_after_a_throw_aborts_with_no_kind()
    {
        using var api = Queued();
        var tries = new StrongBox<int>(0);
        var site = new ScriptedLookupSite
        (
            (lookup, _) =>
            {
                tries.Value++;

                return tries.Value <= RunWorker.Retries + 1
                    ? throw new TimeoutException("The room list did not load.")
                    : Task.FromResult(new RoomsResult(lookup.Attempt, Rooms: null, "The cards did not read."));
            },
            NoFlightSet
        );

        var run = await ScraperRun.StartAsync(["run"], Configured, network: api.Network, site: site);

        Assert.Equal(ExitCode.BreakerTripped, run.ExitCode);
        var aborted = Aborted(api);
        Assert.NotNull(aborted);
        Assert.Equal("10 lookups in a row failed on the site. The last: The cards did not read.", aborted.Reason);
        Assert.Null(aborted.Kind);
    }



    private static RunApi Queued()
    {
        var api = new RunApi();
        for (var number = 1; number <= RunWorker.FailuresToTrip; number++)
        {
            api.Lookups.Enqueue(RunApi.Lookup(number));
        }

        return api;
    }



    private static AbortRunRequest? Aborted(RunApi api) =>
        JsonSerializer.Deserialize(Assert.Single(api.BodiesTo("/abort")), ContractsJson.Default.AbortRunRequest);
}
