using Wolfgang.Barefoot.Contracts.SystemStatus;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The readiness operations, through the real <see cref="ApiClient.ApiClient"/> to the real host
/// (ADR 0010 §5).
/// </summary>
public sealed class ReadinessContractTests
{
    [Fact]
    public async Task GetAsync_when_the_database_is_ready_says_so_to_a_caller_who_is_not_signed_in()
    {
        await using var host = await ContractHost.StartAsync(signedIn: false);
        var client = host.Client();

        var readiness = await client.Readiness.GetAsync(CancellationToken.None);

        Assert.Equal(ReadinessStatus.Ready, readiness.State);
        Assert.Empty(readiness.PendingMigrations);
    }



    [Fact]
    public async Task GetAsync_when_the_database_is_not_ready_says_it_is_not_without_retrying()
    {
        await using var host = await ContractHost.StartAsync(ready: false);
        var client = host.Client();

        var readiness = await client.Readiness.GetAsync(CancellationToken.None);

        Assert.NotEqual(ReadinessStatus.Ready, readiness.State);
    }



    [Fact]
    public async Task GetSchemaAsync_when_the_schema_is_current_says_it_is_up_to_date()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var schema = await client.Readiness.GetSchemaAsync(CancellationToken.None);

        Assert.True(schema.UpToDate);
    }
}
