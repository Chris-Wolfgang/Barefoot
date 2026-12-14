namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The dashboard operations, through the real <see cref="ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5).
/// </summary>
public sealed class DashboardContractTests
{
    [Fact]
    public async Task GetAsync_when_nothing_ran_counts_the_active_searches_and_gives_no_digest()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(SearchContractTests.Winter, ownerId: null, CancellationToken.None);
        await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);

        var dashboard = await client.Dashboard.GetAsync(CancellationToken.None);

        Assert.Equal((1, null, null), (dashboard.ActiveSearchCount, dashboard.LastSearchedUtc, dashboard.LatestDigest));
        Assert.Empty(dashboard.Movers);
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_nothing_ran_is_empty()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        Assert.Empty(await client.Dashboard.ListRecentResultsAsync(CancellationToken.None));
    }
}
