using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// <see cref="ApiExitCodes"/> on what the real host answers (docs/MIGRATE.md, Exit codes): the code a
/// headless tool ends with.
/// </summary>
public sealed class ExitCodeContractTests
{
    /// <summary>At least the longest wait of the client between two sends (ADR 0010 §7).</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);



    [Fact]
    public async Task Of_when_the_database_never_became_ready_is_DatabaseUnavailable()
    {
        await using var host = await ContractHost.StartAsync(ready: false);
        var client = host.Client();
        var call = client.Settings.ListAsync(CancellationToken.None);

        while (!call.IsCompleted)
        {
            host.Clock.Advance(LongestWait);
            await Task.Yield();
        }

        Exception? failure = null;

        try
        {
            await call;
        }
        catch (ApiCallException caught)
        {
            failure = caught;
        }

        Assert.NotNull(failure);
        Assert.Equal(ExitCode.DatabaseUnavailable, ApiExitCodes.Of(failure));
    }



    [Fact]
    public async Task Of_when_the_caller_is_not_signed_in_is_left_to_the_tool()
    {
        await using var host = await ContractHost.StartAsync(signedIn: false);
        var client = host.Client();

        var failure = await Assert.ThrowsAnyAsync<Exception>(() => client.Settings.ListAsync(CancellationToken.None));

        Assert.Null(ApiExitCodes.Of(failure));
    }
}
