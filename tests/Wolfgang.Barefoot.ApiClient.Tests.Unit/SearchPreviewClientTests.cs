using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="SearchPreviewClient"/>: a preview posts the definition, signed in, and reads the answer.
/// </summary>
public sealed class SearchPreviewClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly SearchDefinition Definition = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
    };



    [Fact]
    public async Task PreviewAsync_when_called_posts_the_definition_and_reads_the_preview()
    {
        var answer = new SearchPreviewResponse(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 2), false, 1, 2, 2, 1, 2, 6.5m, 1, ["Cove"]);
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(answer, ContractsJson.Default.SearchPreviewResponse)));
        using var http = handler.Client(Root);

        var read = await ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).SearchPreview.PreviewAsync(Definition, CancellationToken.None);

        Assert.Equal(answer with { OfflineResorts = read.OfflineResorts }, read);
        Assert.Equal(["Cove"], read.OfflineResorts);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/searches/preview"), "Bearer token", IfMatch: null, JsonSerializer.Serialize(Definition, ContractsJson.Default.SearchDefinition)),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task PreviewAsync_when_given_no_definition_throws()
    {
        using var http = new HttpClient();

        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).SearchPreview.PreviewAsync(null!, CancellationToken.None));
    }
}
