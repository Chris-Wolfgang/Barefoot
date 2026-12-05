using Wolfgang.Barefoot.Business.Versioning;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Versioning;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Versioning;

/// <summary>
/// Answering which contract the API serves (ADR 0010 §8).
/// </summary>
public sealed class VersionServiceTests
{
    [Fact]
    public async Task GetVersionAsync_when_asked_gives_the_build_and_the_contract_it_serves()
    {
        var service = new VersionService("1.2.3");

        var version = await service.GetVersionAsync(CancellationToken.None);

        Assert.Equal
        (
            new VersionResponse("1.2.3", ContractVersion.Name, ContractVersion.Revision),
            version
        );
    }



    [Fact]
    public async Task GetVersionAsync_when_a_client_of_the_same_build_checks_it_is_compatible()
    {
        var service = new VersionService("1.2.3");

        var version = await service.GetVersionAsync(CancellationToken.None);

        Assert.Equal(VersionCompatibility.Compatible, VersionCheck.Evaluate(version));
    }



    [Fact]
    public async Task GetVersionAsync_when_the_call_is_already_stopped_throws()
    {
        var service = new VersionService("1.2.3");
        using var stopped = new CancellationTokenSource();
        await stopped.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => service.GetVersionAsync(stopped.Token)
        );
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_when_the_build_version_is_blank_throws(string buildVersion)
    {
        Assert.Throws<ArgumentException>(() => new VersionService(buildVersion));
    }



    [Fact]
    public void Constructor_when_the_build_version_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>(() => new VersionService(null!));
    }
}
