using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Concurrency;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Sends the calls of every client under the version prefix, signs them in when the operation
/// needs a caller, names the version a change is made at, and turns an answer that is not a success
/// into <see cref="ApiCallException"/>.
/// </summary>
internal sealed class ApiTransport
{
    /// <summary>The prefix every route lives under, relative to the API's address (ADR 0010 §3).</summary>
    internal const string RoutePrefix = "api/" + ContractVersion.Name + "/";

    private readonly HttpClient _http;

    private readonly ITokenProvider _tokens;



    /// <summary>
    /// Makes the transport.
    /// </summary>
    /// <param name="http">The client, whose base address is the API's root.</param>
    /// <param name="tokens">Hands out the bearer token of a call that needs a caller.</param>
    internal ApiTransport(HttpClient http, ITokenProvider tokens)
    {
        _http = http;
        _tokens = tokens;
    }



    /// <summary>
    /// Reads one record with <c>GET</c>.
    /// </summary>
    /// <typeparam name="T">The record the operation answers with.</typeparam>
    /// <param name="path">The route below the version prefix, such as <c>version</c>.</param>
    /// <param name="type">How the record is read; from <see cref="ContractsJson"/>.</param>
    /// <param name="signedIn">Whether the operation needs a caller; an anonymous one is sent with no token.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">A success came with no record.</exception>
    internal async Task<T> GetAsync<T>(string path, JsonTypeInfo<T> type, bool signedIn, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, RoutePrefix + path);

        return await ReadAsync(request, type, signedIn, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Sends a change as the caller and reads the record the API answers with.
    /// </summary>
    /// <typeparam name="T">The record the operation answers with.</typeparam>
    /// <param name="method">The method: <c>POST</c> or <c>PUT</c>.</param>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="body">The request's body, or <see langword="null"/> for none.</param>
    /// <param name="version">The version the change is made at, sent as <c>If-Match</c>; <see langword="null"/> for a create.</param>
    /// <param name="type">How the answer is read; from <see cref="ContractsJson"/>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">A success came with no record.</exception>
    internal async Task<T> SendAsync<T>
    (
        HttpMethod method,
        string path,
        HttpContent? body,
        long? version,
        JsonTypeInfo<T> type,
        CancellationToken cancellationToken
    )
    {
        using var request = Change(method, path, body, version);

        return await ReadAsync(request, type, signedIn: true, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Sends a change as the caller that the API answers with no body, such as a <c>DELETE</c>.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="version">The version the change is made at, sent as <c>If-Match</c>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    internal async Task SendAsync(HttpMethod method, string path, long version, CancellationToken cancellationToken)
    {
        using var request = Change(method, path, body: null, version);
        using var response = await ExchangeAsync(request, signedIn: true, cancellationToken).ConfigureAwait(false);
    }



    private static HttpRequestMessage Change(HttpMethod method, string path, HttpContent? body, long? version)
    {
        var request = new HttpRequestMessage(method, RoutePrefix + path) { Content = body };

        if (version is { } at)
        {
            request.Headers.IfMatch.Add(EntityTagHeaderValue.Parse(EntityTag.Of(at)));
        }

        return request;
    }



    private async Task<T> ReadAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> type, bool signedIn, CancellationToken cancellationToken)
    {
        using var response = await ExchangeAsync(request, signedIn, cancellationToken).ConfigureAwait(false);

        // A success always carries the record; one that does not is not this contract.
        return await response
            .Content
            .ReadFromJsonAsync(type, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new JsonException("The API answered with an empty body.");
    }



    /// <summary>
    /// Sends the request, signed in when asked, and answers the response when it is a success.
    /// </summary>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    private async Task<HttpResponseMessage> ExchangeAsync(HttpRequestMessage request, bool signedIn, CancellationToken cancellationToken)
    {
        if (signedIn)
        {
            var token = await _tokens
                .GetTokenAsync(cancellationToken)
                .ConfigureAwait(false);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await _http
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using (response)
        {
            throw new ApiCallException(response.StatusCode, await ProblemOfAsync(response, cancellationToken).ConfigureAwait(false));
        }
    }



    /// <summary>
    /// The problem details of an answer that is not a success, or <see langword="null"/> when its
    /// body is not one: a proxy or a gateway can answer before the API does.
    /// </summary>
    private static async Task<ProblemResponse?> ProblemOfAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response
                .Content
                .ReadFromJsonAsync(ContractsJson.Default.ProblemResponse, cancellationToken)
                .ConfigureAwait(false);
        }
        // Stryker disable once Block : without the block the method answers null all the same.
        catch (JsonException)
        {
            return null;
        }
    }
}
