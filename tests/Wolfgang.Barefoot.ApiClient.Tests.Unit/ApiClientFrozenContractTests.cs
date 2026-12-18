using System.Net;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiClient.EnsureCompatibleAsync"/> against an API that serves a frozen contract version
/// (ADR 0010 §8): a frozen version changes only additively, so only an API older than the client is
/// refused.
/// </summary>
public sealed class ApiClientFrozenContractTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task EnsureCompatibleAsync_when_a_frozen_API_is_newer_lets_the_caller_go_on()
    {
        using var handler = Serving("v1", revision: 5);
        using var http = handler.Client(Root);

        await ApiClient
            .Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4)
            .EnsureCompatibleAsync(CancellationToken.None);

        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_a_frozen_API_has_the_same_revision_lets_the_caller_go_on()
    {
        using var handler = Serving("v1", revision: 4);
        using var http = handler.Client(Root);

        await ApiClient
            .Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4)
            .EnsureCompatibleAsync(CancellationToken.None);

        Assert.Single(handler.Requests);
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_a_frozen_API_is_older_says_to_deploy_the_API()
    {
        using var handler = Serving("v1", revision: 3);
        using var http = handler.Client(Root);

        var mismatch = await Assert.ThrowsAsync<ContractMismatchException>
        (
            () => ApiClient
                .Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4)
                .EnsureCompatibleAsync(CancellationToken.None)
        );

        Assert.Equal("The API is older than this tool. Deploy the API.", mismatch.Message);
        Assert.Equal((3, 4, true), (mismatch.ApiRevision, mismatch.ClientRevision, mismatch.ApiIsOlder));
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_an_unstable_API_is_newer_still_says_to_update_the_tool()
    {
        using var handler = Serving("v0", revision: 5);
        using var http = handler.Client(Root);

        var mismatch = await Assert.ThrowsAsync<ContractMismatchException>
        (
            () => ApiClient
                .Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4)
                .EnsureCompatibleAsync(CancellationToken.None)
        );

        Assert.Equal("This tool is older than the API. Update it.", mismatch.Message);
        Assert.Equal((5, 4, false), (mismatch.ApiRevision, mismatch.ClientRevision, mismatch.ApiIsOlder));
    }



    private static RecordingHttpHandler Serving(string contractVersion, int revision)
    {
        return new RecordingHttpHandler
        (
            _ => RecordingHttpHandler.Json(HttpStatusCode.OK, $$"""{"buildVersion":"1.2.3","contractVersion":"{{contractVersion}}","revision":{{revision}}}""")
        );
    }
}
