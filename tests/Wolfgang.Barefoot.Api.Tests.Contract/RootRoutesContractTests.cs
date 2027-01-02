using System.Net;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// <c>GET /version</c> and <c>GET /readiness</c> at the root, outside the version prefix (ADR 0017 §10,
/// Barefoot#913), and their <c>/api/v0/</c> copies for the clients built before they moved.
/// </summary>
public sealed class RootRoutesContractTests
{
    [Fact]
    public async Task GetVersionAsync_when_the_database_is_not_ready_answers_a_caller_not_signed_in_as_readiness_does()
    {
        await using var host = await ContractHost.StartAsync(signedIn: false, ready: false);
        var client = host.Client();

        var version = await client.Version.GetVersionAsync(CancellationToken.None);
        var readiness = await client.Readiness.GetAsync(CancellationToken.None);

        Assert.Equal(ContractVersion.Revision, version.Revision);
        Assert.NotEqual(ReadinessStatus.Ready, readiness.State);
    }



    [Theory]
    [InlineData("/version")]
    [InlineData("/readiness")]
    [InlineData("/api/v0/version")]
    [InlineData("/api/v0/readiness")]
    public async Task Get_when_the_caller_is_not_signed_in_and_the_database_is_not_ready_answers_200(string route)
    {
        await using var host = await ContractHost.StartAsync(signedIn: false, ready: false);
        using var http = host.Http();

        using var response = await http.GetAsync(new Uri(route, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
