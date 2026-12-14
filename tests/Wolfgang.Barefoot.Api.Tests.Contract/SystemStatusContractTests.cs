using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The system-status operations, through the real <see cref="ApiClient.ApiClient"/> to the real host
/// and a database (ADR 0010 §5).
/// </summary>
public sealed class SystemStatusContractTests
{
    [Fact]
    public async Task GetDashboardAsync_when_nothing_ran_counts_no_run_no_user_and_no_search()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var dashboard = await client.SystemStatus.GetDashboardAsync(CancellationToken.None);

        Assert.Equal((null, 0, 0), (dashboard.LastRun, dashboard.UserCount, dashboard.ActiveSearchCount));
    }



    [Fact]
    public async Task GetRunningAsync_when_the_schema_is_current_says_so_with_the_contract_the_client_speaks()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var running = await client.SystemStatus.GetRunningAsync(CancellationToken.None);

        Assert.Equal((ContractVersion.Name, ContractVersion.Revision, true), (running.ContractVersion, running.Revision, running.SchemaUpToDate));
    }
}
