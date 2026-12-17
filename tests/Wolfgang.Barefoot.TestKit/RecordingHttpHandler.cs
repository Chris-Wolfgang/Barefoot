using System.Net;
using System.Text;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Stands in for the network under an <see cref="HttpClient"/>: it keeps every request it is sent
/// and answers each with what the test gave it.
/// </summary>
/// <param name="answer">Makes the answer to a request.</param>
public sealed class RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    private readonly List<RecordedRequest> _requests = [];



    /// <summary>The requests sent, in order.</summary>
    public IReadOnlyList<RecordedRequest> Requests => _requests;



    /// <summary>
    /// An answer with a JSON body.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <param name="json">The body.</param>
    public static HttpResponseMessage Json(HttpStatusCode status, string json)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }



    /// <summary>
    /// A client over this handler whose base address is <paramref name="root"/>.
    /// </summary>
    /// <param name="root">The API's root, ending in <c>/</c>.</param>
    /// <remarks>
    /// Disposing the client disposes this handler too, which holds nothing to release: it still
    /// records, and another client can be made over it.
    /// </remarks>
    public HttpClient Client(Uri root)
    {
        return new HttpClient(this) { BaseAddress = root };
    }



    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var ifMatch = request.Headers.IfMatch.Count == 0
            ? null
            : request.Headers.IfMatch.ToString();
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var body = request.Content is null
            ? null
            : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        _requests.Add
        (
            new RecordedRequest
            (
                request.Method,
                request.RequestUri!,
                request.Headers.Authorization?.ToString(),
                ifMatch,
                body
            )
        );

        return answer(request);
    }
}
