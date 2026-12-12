using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="SearchClient"/>: each <see cref="Core.Searches.ISearchService"/> call becomes the
/// operation it is bound to, signed in, with its version as <c>If-Match</c> where it changes a search.
/// </summary>
public sealed class SearchClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("10000000-0000-4000-8000-000000000007");

    private static readonly Guid Owner = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly SearchDefinition Definition = new()
    {
        Name = "Spring",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
    };

    private static readonly string DefinitionJson = JsonSerializer.Serialize(Definition, ContractsJson.Default.SearchDefinition);

    private static readonly string Answer = JsonSerializer.Serialize(new SearchResponse(Id, Owner, SearchStatus.Active, 4, Definition), ContractsJson.Default.SearchResponse);



    [Fact]
    public async Task ListAsync_when_given_a_filter_and_a_page_sends_each_given_value_and_reads_the_page()
    {
        var page = JsonSerializer.Serialize(new Page<SearchResponse>([], "next", null, 25, 62), ContractsJson.Default.PageSearchResponse);
        using var handler = Answering(HttpStatusCode.OK, page);
        using var http = handler.Client(Root);

        var read = await Client(http).ListAsync(new SearchFilter(SearchStatus.Active, "spring break", Owner), new PageRequest(After: "abc=", Size: 25), CancellationToken.None);

        Assert.Equal(("next", 25, 62), (read.NextCursor, read.FirstItemIndex, read.TotalCount));
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/searches?status=Active&find=spring%20break&ownerId={Owner}&after=abc%3D&size=25"), "Bearer token"),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListAsync_when_given_nothing_to_narrow_by_sends_no_query()
    {
        using var handler = Answering(HttpStatusCode.OK, """{"items":[],"nextCursor":null,"previousCursor":null,"firstItemIndex":0,"totalCount":0}""");
        using var http = handler.Client(Root);

        await Client(http).ListAsync(new SearchFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal(new Uri(Root, "api/v0/searches"), Assert.Single(handler.Requests).Uri);
    }



    [Fact]
    public async Task GetAsync_when_called_reads_the_search()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        var search = await Client(http).GetAsync(Id, CancellationToken.None);

        Assert.Equal((Id, Owner, SearchStatus.Active, 4L), (search.Id, search.OwnerId, search.Status, search.Version));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/searches/{Id}"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task CreateAsync_when_given_no_owner_posts_a_search_of_the_callers_own()
    {
        using var handler = Answering(HttpStatusCode.Created, Answer);
        using var http = handler.Client(Root);

        var created = await Client(http).CreateAsync(Definition, ownerId: null, CancellationToken.None);

        Assert.Equal(Id, created.Id);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/searches"), "Bearer token", IfMatch: null, DefinitionJson), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task CreateAsync_when_given_an_owner_posts_the_search_for_that_user()
    {
        using var handler = Answering(HttpStatusCode.Created, Answer);
        using var http = handler.Client(Root);

        await Client(http).CreateAsync(Definition, Owner, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/users/{Owner}/searches"), "Bearer token", IfMatch: null, DefinitionJson), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task UpdateAsync_when_called_puts_the_definition_at_the_version()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        var updated = await Client(http).UpdateAsync(Id, 3, Definition, CancellationToken.None);

        Assert.Equal(4, updated.Version);
        Assert.Equal(new RecordedRequest(HttpMethod.Put, new Uri(Root, $"api/v0/searches/{Id}"), "Bearer token", "\"3\"", DefinitionJson), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ActivateAsync_when_called_posts_to_its_route_at_the_version()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        await Client(http).ActivateAsync(Id, 3, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/searches/{Id}/activate"), "Bearer token", "\"3\""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task DeactivateAsync_when_called_posts_to_its_route_at_the_version()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        await Client(http).DeactivateAsync(Id, 4, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/searches/{Id}/deactivate"), "Bearer token", "\"4\""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task DeleteAsync_when_called_deletes_at_the_version()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).DeleteAsync(Id, 3, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Delete, new Uri(Root, $"api/v0/searches/{Id}"), "Bearer token", "\"3\""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task DeleteAsync_when_the_version_is_stale_throws_the_APIs_answer()
    {
        using var handler = Answering(HttpStatusCode.PreconditionFailed, """{"type":"t","status":412,"detail":"The search has changed.","code":"precondition.failed","severity":"Error","traceId":"x"}""");
        using var http = handler.Client(Root);

        var failed = await Assert.ThrowsAsync<ApiCallException>(() => Client(http).DeleteAsync(Id, 3, CancellationToken.None));

        Assert.Equal(("precondition.failed", HttpStatusCode.PreconditionFailed), (failed.Problem!.Code, failed.Status));
    }



    [Fact]
    public async Task Calls_when_a_required_value_is_missing_throw_before_sending()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => client.ListAsync(null!, new PageRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => client.ListAsync(new SearchFilter(), null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => client.CreateAsync(null!, ownerId: null, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => client.UpdateAsync(Id, 3, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Searches.ISearchService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Searches;
    }



    private static RecordingHttpHandler Answering(HttpStatusCode status, string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(status, json));
    }
}
