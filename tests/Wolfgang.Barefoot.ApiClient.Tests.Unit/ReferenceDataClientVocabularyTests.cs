using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ReferenceDataClient.ListVocabularyAsync"/> calls <c>listVocabulary</c>, signed in, with
/// the vocabulary, the text found and the page it is given.
/// </summary>
public sealed class ReferenceDataClientVocabularyTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly VocabularyValueResponse Ocean = new
    (
        Guid.Parse("60000000-0000-4000-8000-000000000007"),
        VocabularyKind.RoomView,
        "Oceanview",
        TestClock.DefaultStart,
        RunsSinceSeenCount: 1,
        IsStale: false,
        SearchCount: null
    );



    [Fact]
    public async Task ListVocabularyAsync_when_given_a_kind_text_and_a_page_sends_them_all()
    {
        using var handler = Answering(new Page<VocabularyValueResponse>([Ocean], "next", null, 0, 3));
        using var http = handler.Client(Root);

        var page = await Client(http).ListVocabularyAsync(VocabularyKind.RoomView, "ocean view", new PageRequest(After: "a", Sort: "-value", Size: 1), CancellationToken.None);

        Assert.Equal(Ocean, Assert.Single(page.Items));
        Assert.Equal(("next", (string?)null, 3), (page.NextCursor, page.PreviousCursor, page.TotalCount));
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/vocabulary?kind=RoomView&find=ocean%20view&after=a&sort=-value&size=1"), "Bearer token"),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListVocabularyAsync_when_given_no_kind_or_text_sends_only_the_page()
    {
        using var handler = Answering(new Page<VocabularyValueResponse>([], null, null, 0, 0));
        using var http = handler.Client(Root);

        var page = await Client(http).ListVocabularyAsync(kind: null, find: null, new PageRequest(), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/vocabulary"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListVocabularyAsync_when_given_no_page_throws_as_its_siblings_do()
    {
        using var handler = Answering(new Page<VocabularyValueResponse>([], null, null, 0, 0));
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("page", () => Client(http).ListVocabularyAsync(kind: null, find: null, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static IReferenceDataService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).ReferenceData;
    }



    private static RecordingHttpHandler Answering(Page<VocabularyValueResponse> page)
    {
        var json = JsonSerializer.Serialize(page, ContractsJson.Default.PageVocabularyValueResponse);

        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
