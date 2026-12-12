using System.Net;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="CatalogClient"/>: each <see cref="Core.Catalog.ICatalogService"/> call posts its snapshot
/// to the operation it is bound to, signed in.
/// </summary>
public sealed class CatalogClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private const string Answer = """{"addedCount":2,"updatedCount":1,"deactivatedCount":0,"warnings":["one"]}""";



    [Fact]
    public async Task RefreshAirportsAsync_when_called_posts_the_snapshot_and_reads_the_counts()
    {
        using var handler = Answering();
        using var http = handler.Client(Root);

        var refreshed = await Client(http).RefreshAirportsAsync(new AirportSnapshot([]), CancellationToken.None);

        Assert.Equal((2, 1, 0, "one"), (refreshed.AddedCount, refreshed.UpdatedCount, refreshed.DeactivatedCount, Assert.Single(refreshed.Warnings)));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/catalog/airports"), "Bearer token", IfMatch: null, """{"airports":[]}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task RefreshResortsAsync_when_called_posts_the_snapshot_and_reads_the_counts()
    {
        using var handler = Answering();
        using var http = handler.Client(Root);

        var refreshed = await Client(http).RefreshResortsAsync(new ResortSnapshot([]), CancellationToken.None);

        Assert.Equal(2, refreshed.AddedCount);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/catalog/resorts"), "Bearer token", IfMatch: null, """{"resorts":[]}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Refreshes_when_the_snapshot_is_missing_throw_before_sending()
    {
        using var handler = Answering();
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("snapshot", () => client.RefreshAirportsAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("snapshot", () => client.RefreshResortsAsync(null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Catalog.ICatalogService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Catalog;
    }



    private static RecordingHttpHandler Answering()
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, Answer));
    }
}
