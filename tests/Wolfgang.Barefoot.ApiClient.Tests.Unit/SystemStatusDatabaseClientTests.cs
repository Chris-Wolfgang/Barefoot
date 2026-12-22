using System.Net;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="SystemStatusClient.GetDatabaseStatusAsync"/> reads <c>getDatabaseStatus</c>, signed in (Barefoot#130).
/// </summary>
public sealed class SystemStatusDatabaseClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Theory]
    [InlineData("Online", DatabaseStatus.Online)]
    [InlineData("Paused", DatabaseStatus.Paused)]
    [InlineData("NotSet", DatabaseStatus.NotSet)]
    public async Task GetDatabaseStatusAsync_when_called_reads_the_status(string sent, DatabaseStatus expected)
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, $$"""{"status":"{{sent}}"}"""));
        using var http = handler.Client(Root);

        var read = await ApiClient
            .Create(http, new FixedTokenProvider("token"), TestClock.Create())
            .SystemStatus
            .GetDatabaseStatusAsync(CancellationToken.None);

        Assert.Equal(new DatabaseStatusResponse(expected), read);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/system/database"), "Bearer token"), Assert.Single(handler.Requests));
    }
}
