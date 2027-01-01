using System.Net;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

public sealed class VersionClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task GetVersionAsync_when_called_reads_the_version_anonymously()
    {
        var tokens = new FixedTokenProvider("token");
        using var handler = new RecordingHttpHandler
        (
            _ => RecordingHttpHandler.Json(HttpStatusCode.OK, """{"buildVersion":"1.2.3","contractVersion":"v0","revision":1}""")
        );
        using var http = handler.Client(Root);

        var version = await ApiClient.Create(http, tokens, TestClock.Create()).Version.GetVersionAsync(CancellationToken.None);

        Assert.Equal(new VersionResponse("1.2.3", "v0", 1), version);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "version"), Authorization: null), Assert.Single(handler.Requests));
        Assert.Equal(0, tokens.Requests);
    }



    [Fact]
    public async Task GetVersionAsync_when_the_api_is_below_a_path_asks_the_root_of_that_path_not_the_version_prefix()
    {
        var below = new Uri("https://example.com/barefoot/");
        using var handler = new RecordingHttpHandler
        (
            _ => RecordingHttpHandler.Json(HttpStatusCode.OK, """{"buildVersion":"1.2.3","contractVersion":"v0","revision":1}""")
        );
        using var http = handler.Client(below);

        await ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Version.GetVersionAsync(CancellationToken.None);

        Assert.Equal(new Uri("https://example.com/barefoot/version"), Assert.Single(handler.Requests).Uri);
    }
}
