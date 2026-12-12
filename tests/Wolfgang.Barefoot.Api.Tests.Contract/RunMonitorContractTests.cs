namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The run-monitor operations, through the real <see cref="ApiClient.ApiClient"/> to the real host and
/// a database (ADR 0010 §5).
/// </summary>
public sealed class RunMonitorContractTests
{
    [Fact]
    public async Task GetCurrentAsync_when_nothing_runs_reads_the_204_as_none()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        Assert.Null(await client.RunMonitor.GetCurrentAsync(CancellationToken.None));
    }



    [Fact]
    public async Task GetCurrentAsync_when_a_run_started_gives_its_progress()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);
        await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);
        var started = await client.Runs.StartAsync(new("scheduled"), CancellationToken.None);

        var current = await client.RunMonitor.GetCurrentAsync(CancellationToken.None);

        Assert.Equal(started.Id, current?.Id);
    }



    [Fact]
    public async Task ListHistoryAsync_when_nothing_ran_gives_an_empty_page()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var page = await client.RunMonitor.ListHistoryAsync(new(), CancellationToken.None);

        Assert.Equal((0, null), (page.TotalCount, page.NextCursor));
    }
}
