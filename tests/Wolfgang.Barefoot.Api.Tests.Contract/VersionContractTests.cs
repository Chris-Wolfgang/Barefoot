using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// The version the host serves, through the real <see cref="ApiClient.ApiClient"/> (ADR 0010 §8): the
/// client and the host speak the same contract.
/// </summary>
public sealed class VersionContractTests
{
    [Fact]
    public async Task GetVersionAsync_when_called_without_a_caller_gives_the_contract_the_client_speaks()
    {
        await using var host = await ContractHost.StartAsync(signedIn: false);
        var client = host.Client();

        var version = await client.Version.GetVersionAsync(CancellationToken.None);

        Assert.Equal((ContractVersion.Name, ContractVersion.Revision), (version.ContractVersion, version.Revision));
        Assert.False(string.IsNullOrWhiteSpace(version.BuildVersion));
    }
}
