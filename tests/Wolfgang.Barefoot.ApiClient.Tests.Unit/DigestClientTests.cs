using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="DigestClient"/>: each <see cref="Core.Digests.IDigestService"/> call becomes the
/// operation it is bound to, signed in, with its filter as the query.
/// </summary>
public sealed class DigestClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("d0000000-0000-4000-8000-00000000000d");

    private static readonly Guid Run = Guid.Parse("e0000000-0000-4000-8000-00000000000e");

    private static readonly Guid Search = Guid.Parse("f0000000-0000-4000-8000-00000000000f");

    private static readonly Guid Owner = Guid.Parse("10000000-0000-4000-8000-0000000000aa");

    private static readonly DigestDeliveryResponse Delivery = new(Id, Search, Run, "pat@example.com", "Spring", DeliveryStatus.Failed, 2, TestClock.DefaultStart, SentUtc: null);

    private static readonly string Answer = JsonSerializer.Serialize(Delivery, ContractsJson.Default.DigestDeliveryResponse);

    private const string EmptyPage = """{"items":[],"nextCursor":null,"previousCursor":null,"firstItemIndex":0,"totalCount":0}""";



    [Fact]
    public async Task SendPendingAsync_when_called_posts_to_the_runs_route()
    {
        using var handler = Answering("""{"sentCount":3,"failedCount":1}""");
        using var http = handler.Client(Root);

        var sent = await Client(http).SendPendingAsync(Run, CancellationToken.None);

        Assert.Equal(new DigestSendResponse(3, 1), sent);
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{Run}/digests/send"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListAsync_when_every_filter_value_is_given_sends_each_in_order()
    {
        using var handler = Answering(EmptyPage);
        using var http = handler.Client(Root);
        var filter = new DigestFilter(Search, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), "spring", UndeliveredOnly: true, DeliveryStatus.Failed, Run, Owner, "pat@example.com");

        await Client(http).ListAsync(filter, new PageRequest(Sort: "created", Size: 50), CancellationToken.None);

        Assert.Equal
        (
            new Uri(Root, $"api/v0/digests?searchId={Search}&from=2026-12-01&to=2026-12-31&text=spring&undeliveredOnly=true&status=Failed&runId={Run}&ownerId={Owner}&address=pat%40example.com&sort=created&size=50"),
            Assert.Single(handler.Requests).Uri
        );
    }



    [Fact]
    public async Task ListMineAsync_when_nothing_narrows_reads_the_callers_own_with_no_query()
    {
        using var handler = Answering(EmptyPage);
        using var http = handler.Client(Root);

        var page = await Client(http).ListMineAsync(new DigestFilter(), new PageRequest(), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/digests/mine"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetContentAsync_when_given_a_delivery_reads_its_content()
    {
        var content = new DigestContentResponse(Id, "Spring", "<p>hi</p>", "hi");
        using var handler = Answering(JsonSerializer.Serialize(content, ContractsJson.Default.DigestContentResponse));
        using var http = handler.Client(Root);

        Assert.Equal(content, await Client(http).GetContentAsync(Id, CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/digests/{Id}"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ResendAsync_when_given_a_delivery_posts_to_its_resend_route()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        Assert.Equal(Delivery, await Client(http).ResendAsync(Id, CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/digests/{Id}/resend"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ResendFailedAsync_when_called_posts_once_and_reads_the_counts()
    {
        using var handler = Answering("""{"sentCount":4,"failedCount":0}""");
        using var http = handler.Client(Root);

        Assert.Equal(new DigestSendResponse(4, 0), await ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Digests.ResendFailedAsync(CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, "api/v0/digests/resend-failed"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Lists_when_a_required_value_is_missing_throw_before_sending()
    {
        using var handler = Answering(EmptyPage);
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => client.ListAsync(null!, new PageRequest(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => client.ListMineAsync(new DigestFilter(), null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Digests.IDigestService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Digests;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
