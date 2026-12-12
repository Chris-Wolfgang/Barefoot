using System.Net;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiClient"/>: made over one <see cref="HttpClient"/>, it checks the API's contract
/// revision before the first real call (ADR 0010 §6, §8).
/// </summary>
public sealed class ApiClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public void Create_when_a_part_is_missing_throws()
    {
        using var http = new HttpClient();

        Assert.Throws<ArgumentNullException>("http", () => ApiClient.Create(null!, new FixedTokenProvider("token"), TestClock.Create()));
        Assert.Throws<ArgumentNullException>("tokens", () => ApiClient.Create(http, null!, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("clock", () => ApiClient.Create(http, new FixedTokenProvider("token"), null!));
    }



    [Fact]
    public void Create_when_given_no_revision_compares_with_the_one_it_was_built_for()
    {
        using var http = new HttpClient();

        Assert.Equal(ContractVersion.Revision, ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Revision);
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_the_revisions_are_equal_asks_once_and_lets_the_caller_go_on()
    {
        using var handler = Serving(revision: 4);
        using var http = handler.Client(Root);

        await ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4).EnsureCompatibleAsync(CancellationToken.None);

        Assert.Equal(new Uri(Root, "api/v0/version"), Assert.Single(handler.Requests).Uri);
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_the_API_is_older_says_to_deploy_the_API()
    {
        using var handler = Serving(revision: 3);
        using var http = handler.Client(Root);

        var mismatch = await Assert.ThrowsAsync<ContractMismatchException>(() => ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4).EnsureCompatibleAsync(CancellationToken.None));

        Assert.Equal("The API is older than this tool. Deploy the API.", mismatch.Message);
        Assert.Equal((3, 4, true), (mismatch.ApiRevision, mismatch.ClientRevision, mismatch.ApiIsOlder));
    }



    [Fact]
    public async Task EnsureCompatibleAsync_when_the_API_is_newer_says_to_update_the_tool()
    {
        using var handler = Serving(revision: 5);
        using var http = handler.Client(Root);

        var mismatch = await Assert.ThrowsAsync<ContractMismatchException>(() => ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create(), revision: 4).EnsureCompatibleAsync(CancellationToken.None));

        Assert.Equal("This tool is older than the API. Update it.", mismatch.Message);
        Assert.Equal((5, 4, false), (mismatch.ApiRevision, mismatch.ClientRevision, mismatch.ApiIsOlder));
    }



    private static RecordingHttpHandler Serving(int revision)
    {
        return new RecordingHttpHandler
        (
            _ => RecordingHttpHandler.Json(HttpStatusCode.OK, $$"""{"buildVersion":"1.2.3","contractVersion":"v0","revision":{{revision}}}""")
        );
    }
}
