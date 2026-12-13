using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The worker's side of a run, through the real <see cref="ApiClient.ApiClient"/> to the real host and
/// a database (ADR 0010 §5): start, claim, report, complete and finish.
/// </summary>
public sealed class RunContractTests
{
    [Fact]
    public async Task StartAsync_when_a_search_is_active_runs_it()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var search = await ActiveSearchAsync(client);

        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        Assert.Equal(search, Assert.Single(run.SearchIds));
    }



    [Fact]
    public async Task ResumeAsync_when_nothing_was_stopped_reads_the_problem_as_none()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        Assert.Null(await client.Runs.ResumeAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_is_waiting_leases_it_for_the_search_of_the_run()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        await ActiveSearchAsync(client);
        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        var lookup = await client.Runs.ClaimLookupAsync(run.Id, new ClaimRequest("worker-1"), CancellationToken.None);

        Assert.NotNull(lookup);
        Assert.Equal(("RES1", 2), (lookup.ResortCode, lookup.AdultCount));
    }



    [Fact]
    public async Task ReportRoomsAsync_when_every_lookup_is_reported_lets_the_search_complete_and_the_run_finish()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var search = await ActiveSearchAsync(client);
        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        while (await client.Runs.ClaimLookupAsync(run.Id, new ClaimRequest("worker-1"), CancellationToken.None) is { } lookup)
        {
            await client.Runs.ReportRoomsAsync(run.Id, lookup.RequestId, new RoomsResult(lookup.Attempt, [], null), CancellationToken.None);
        }

        var completed = await client.Runs.CompleteSearchAsync(run.Id, search, CancellationToken.None);
        var finished = await client.Runs.FinishAsync(run.Id, CancellationToken.None);

        Assert.Equal(search, completed.SearchId);
        Assert.Equal((RunStatus.Complete, RunStatus.Complete), (completed.Outcome, finished.Status));
    }



    [Fact]
    public async Task AbortAsync_when_the_run_is_running_leaves_no_current_run()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        await ActiveSearchAsync(client);
        var run = await client.Runs.StartAsync(new StartRunRequest("scheduled"), CancellationToken.None);

        await client.Runs.AbortAsync(run.Id, new AbortRunRequest("the site is down"), CancellationToken.None);

        Assert.Null(await client.RunMonitor.GetCurrentAsync(CancellationToken.None));
    }



    private static async Task<Guid> ActiveSearchAsync(ApiClient.ApiClient client)
    {
        var created = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);
        var active = await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);

        return active.Id;
    }
}
