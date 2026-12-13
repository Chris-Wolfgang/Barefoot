using System.Net;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class RecordingHttpHandlerTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task Client_when_sent_a_request_records_it_and_answers_with_what_the_test_gave()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.Created, """{"id":7}"""));
        using var http = handler.Client(Root);
        using var request = new HttpRequestMessage(HttpMethod.Put, "api/v0/searches/7");
        request.Content = new StringContent("""{"name":"Spring"}""");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "the-token");
        request.Headers.IfMatch.Add(new System.Net.Http.Headers.EntityTagHeaderValue("\"3\""));

        using var response = await http.SendAsync(request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("""{"id":7}""", await response.Content.ReadAsStringAsync());
        Assert.Equal(new RecordedRequest(HttpMethod.Put, new Uri(Root, "api/v0/searches/7"), "Bearer the-token", "\"3\"", """{"name":"Spring"}"""), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task Client_when_disposed_leaves_the_handler_usable()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));

        using (var first = handler.Client(Root))
        {
            using var answered = await first.GetAsync("api/v0/version");
        }

        using var second = handler.Client(Root);
        using var again = await second.GetAsync("api/v0/version");

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), Authorization: null), handler.Requests[0]);
        var recorded = handler.Requests[1];
        Assert.Equal((HttpMethod.Get, new Uri(Root, "api/v0/version"), (string?)null, (string?)null, (string?)null), (recorded.Method, recorded.Uri, recorded.Authorization, recorded.IfMatch, recorded.Body));
    }



    [Fact]
    public async Task SendAsync_when_cancelled_throws_and_records_nothing()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var invoker = new HttpMessageInvoker(handler, disposeHandler: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(Root, "api/v0/version"));

        await Assert.ThrowsAsync<OperationCanceledException>(() => invoker.SendAsync(request, new CancellationToken(canceled: true)));
        Assert.Empty(handler.Requests);
    }
}
