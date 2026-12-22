using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Obe.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <c>bf-scraper refresh-catalog</c> (ADR 0007, ADR 0017): it reads both lists from the site once the
/// API has answered, posts the airports and then the resorts, and exits by what the API said.
/// </summary>
public sealed class RefreshCatalogTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));

    private static readonly CatalogSnapshots Catalog = new
    (
        new AirportSnapshot([new AirportSnapshotEntry("PHL", "Philadelphia International", "Philadelphia", "PA", "US")]),
        new ResortSnapshot([new ResortSnapshotEntry("RA", "Bay Resort", Brand.Sandals, "Saint Lucia", "UVF")])
    );



    [Fact]
    public async Task RunAsync_when_both_snapshots_apply_posts_the_airports_then_the_resorts_and_exits_Ok()
    {
        using var api = Answering(Changed(2, 1, 0), Changed(0, 0, 1));
        var headed = new List<bool>();

        var run = await ScraperRun.StartAsync
        (
            ["refresh-catalog", "--headed"],
            Configured,
            network: api.Network,
            readCatalog: (window, _) =>
            {
                headed.Add(window);

                return Task.FromResult(Catalog);
            }
        );

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(["GET version", "POST catalog/airports", "POST catalog/resorts"], api.Calls);
        Assert.Equal([true], headed);
        Assert.Equal(["PHL"], JsonSerializer.Deserialize(Assert.Single(api.BodiesTo("/airports")), ContractsJson.Default.AirportSnapshot)!.Airports.Select(airport => airport.Code));
        Assert.Equal(["RA"], JsonSerializer.Deserialize(Assert.Single(api.BodiesTo("/resorts")), ContractsJson.Default.ResortSnapshot)!.Resorts.Select(resort => resort.Code));
        Assert.Equal
        (
            $"airports: 2 added, 1 updated, 0 deactivated, 0 left untouched{Environment.NewLine}resorts: 0 added, 0 updated, 1 deactivated, 0 left untouched{Environment.NewLine}",
            run.Output
        );
        Assert.Empty(run.Error);
    }



    [Fact]
    public async Task RunAsync_when_a_snapshot_leaves_entries_untouched_logs_each_and_exits_Partial()
    {
        using var api = Answering(Changed(0, 0, 0), Changed(0, 0, 0, "RA appeared twice with different gateways."));

        var run = await ScraperRun.StartAsync(["refresh-catalog"], Configured, network: api.Network, readCatalog: (_, _) => Task.FromResult(Catalog));

        Assert.Equal(ExitCode.Partial, run.ExitCode);
        Assert.Contains
        (
            new LoggedLine(LogLevel.Warning, "The resorts snapshot left an entry untouched: RA appeared twice with different gateways.", null),
            run.Logged
        );
        Assert.EndsWith($"resorts: 0 added, 0 updated, 0 deactivated, 1 left untouched{Environment.NewLine}", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_the_airports_are_refused_posts_no_resorts_and_exits_Refused()
    {
        using var api = new RunApi
        {
            Override = route => string.Equals(route, "catalog/airports", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.UnprocessableEntity, "catalog.snapshot_refused")
                : null,
        };

        var run = await ScraperRun.StartAsync(["refresh-catalog"], Configured, network: api.Network, readCatalog: (_, _) => Task.FromResult(Catalog));

        Assert.Equal(ExitCode.Refused, run.ExitCode);
        Assert.Equal(["GET version", "POST catalog/airports"], api.Calls);
        Assert.StartsWith("The API refused the airports snapshot, so nothing more was posted: ", run.Error, StringComparison.Ordinal);
        Assert.Empty(run.Output);
    }



    [Fact]
    public async Task RunAsync_when_the_resorts_are_refused_exits_Refused_after_the_airports()
    {
        using var api = new RunApi
        {
            Override = route => route switch
            {
                "catalog/airports" => Json(Changed(1, 0, 0)),
                "catalog/resorts" => RunApi.Problem(HttpStatusCode.UnprocessableEntity, "catalog.snapshot_refused"),
                _ => null,
            },
        };

        var run = await ScraperRun.StartAsync(["refresh-catalog"], Configured, network: api.Network, readCatalog: (_, _) => Task.FromResult(Catalog));

        Assert.Equal(ExitCode.Refused, run.ExitCode);
        Assert.StartsWith("The API refused the resorts snapshot", run.Error, StringComparison.Ordinal);
        Assert.Equal($"airports: 1 added, 0 updated, 0 deactivated, 0 left untouched{Environment.NewLine}", run.Output);
    }



    [Fact]
    public async Task RunAsync_when_the_API_fails_otherwise_leaves_it_to_the_API_exit_codes()
    {
        using var api = new RunApi
        {
            Override = route => string.Equals(route, "catalog/airports", StringComparison.Ordinal)
                ? RunApi.Problem(HttpStatusCode.BadRequest, "request.invalid")
                : null,
        };

        var run = await ScraperRun.StartAsync(["refresh-catalog"], Configured, network: api.Network, readCatalog: (_, _) => Task.FromResult(Catalog));

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal(["GET version", "POST catalog/airports"], api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_chromium_fails_says_how_to_install_it_and_posts_nothing()
    {
        using var api = new RunApi();

        var run = await ScraperRun.StartAsync
        (
            ["refresh-catalog"],
            Configured,
            network: api.Network,
            readCatalog: (_, _) => throw new PlaywrightException("Executable doesn't exist\nmore")
        );

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal(Chromium.Failed("Chromium failed, so nothing was posted", "Executable doesn't exist") + Environment.NewLine, run.Error);
        Assert.Equal(["GET version"], api.Calls);
        Assert.DoesNotContain(run.Logged, line => line.Level == LogLevel.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_build_has_no_site_says_so_and_exits_Failed_without_a_call()
    {
        using var api = new RunApi();

        var run = await ScraperRun.StartAsync(["refresh-catalog"], Configured, network: api.Network);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal(RefreshCatalogCommand.NoSite + Environment.NewLine, run.Error);
        Assert.Empty(api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_describes_the_verb_and_the_window_option()
    {
        var run = await ScraperRun.StartAsync(["refresh-catalog", "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("Reads the airport and resort lists from the booking site and posts them to the API, the airports first.", run.Output, StringComparison.Ordinal);
        Assert.Contains("Shows Chromium's window while it works. Without it Chromium runs headless.", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ReadCatalog_when_the_operator_has_already_stopped_starts_no_browser()
    {
        await using var opened = new OpenedSites();

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => Program.ReadCatalog(opened)(false, new CancellationToken(canceled: true))
        );
    }



    private static RunApi Answering(CatalogRefreshResponse airports, CatalogRefreshResponse resorts)
    {
        return new RunApi
        {
            Override = route => route switch
            {
                "catalog/airports" => Json(airports),
                "catalog/resorts" => Json(resorts),
                _ => null,
            },
        };
    }



    private static CatalogRefreshResponse Changed(int added, int updated, int deactivated, params string[] warnings) =>
        new(added, updated, deactivated, warnings);



    private static HttpResponseMessage Json(CatalogRefreshResponse changed) =>
        RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(changed, ContractsJson.Default.CatalogRefreshResponse));
}
