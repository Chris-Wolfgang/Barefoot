using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class VersionEndpointTests
{
    private const string Route = "/api/v0/version";



    [Fact]
    public async Task Get_when_the_caller_sends_no_token_returns_the_contract_this_build_serves()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var version = await client.GetFromJsonAsync(Route, ContractsJson.Default.VersionResponse);

        Assert.Equal
        (
            new VersionResponse(VersionEndpoint.Current.BuildVersion, ContractVersion.Name, ContractVersion.Revision),
            version
        );
    }



    [Fact]
    public async Task Get_when_called_writes_camelCase_json()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var body = await client.GetStringAsync(Route);

        Assert.Contains("\"contractVersion\":\"v0\"", body, StringComparison.Ordinal);
        Assert.Contains($"\"revision\":{ContractVersion.Revision}", body, StringComparison.Ordinal);
    }
}
