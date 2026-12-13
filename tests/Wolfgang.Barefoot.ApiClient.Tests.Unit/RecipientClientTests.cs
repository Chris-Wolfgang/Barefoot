using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="RecipientClient"/>: each call becomes the operation it is bound to, signed in, with its
/// version as <c>If-Match</c> where it changes a recipient.
/// </summary>
public sealed class RecipientClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Owner = Guid.Parse("70000000-0000-4000-8000-000000000007");

    private static readonly Guid Id = Guid.Parse("80000000-0000-4000-8000-000000000008");

    private static readonly RecipientResponse Recipient = new(Id, Owner, "pat@example.com", "Pat", 3);

    private static readonly string Answer = JsonSerializer.Serialize(Recipient, ContractsJson.Default.RecipientResponse);

    private const string Body = """{"address":"pat@example.com","displayName":"Pat"}""";



    [Fact]
    public async Task ListOwnAsync_when_called_reads_the_callers_own_book()
    {
        using var handler = Answering("[" + Answer + "]");
        using var http = handler.Client(Root);

        Assert.Equal(Recipient, Assert.Single(await Client(http).ListOwnAsync(CancellationToken.None)));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/recipients"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListAsync_when_given_an_owner_reads_that_users_book()
    {
        using var handler = Answering("[" + Answer + "]");
        using var http = handler.Client(Root);

        Assert.Equal(Recipient, Assert.Single(await Client(http).ListAsync(Owner, CancellationToken.None)));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, $"api/v0/users/{Owner}/recipients"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task CreateAsync_when_called_posts_the_recipient_to_the_owners_book()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        Assert.Equal(Recipient, await Client(http).CreateAsync(Owner, new RecipientRequest("pat@example.com", "Pat"), CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/users/{Owner}/recipients"), "Bearer token", IfMatch: null, Body), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task UpdateAsync_when_called_puts_the_recipient_at_the_version()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);

        await Client(http).UpdateAsync(Owner, Id, 2, new RecipientRequest("pat@example.com", "Pat"), CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Put, new Uri(Root, $"api/v0/users/{Owner}/recipients/{Id}"), "Bearer token", "\"2\"", Body), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task DeleteAsync_when_called_deletes_at_the_version()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).DeleteAsync(Owner, Id, 2, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Delete, new Uri(Root, $"api/v0/users/{Owner}/recipients/{Id}"), "Bearer token", "\"2\""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Changes_when_the_request_is_missing_throw_before_sending()
    {
        using var handler = Answering(Answer);
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.CreateAsync(Owner, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.UpdateAsync(Owner, Id, 2, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static RecipientClient Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Recipients;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
