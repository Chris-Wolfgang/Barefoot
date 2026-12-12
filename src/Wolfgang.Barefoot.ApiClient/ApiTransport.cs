using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Sends the calls of every client under the version prefix, signs them in when the operation
/// needs a caller, and turns an answer that is not a success into <see cref="ApiCallException"/>.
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

        if (signedIn)
        {
            var token = await _tokens
                .GetTokenAsync(cancellationToken)
                .ConfigureAwait(false);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        using var response = await _http
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new ApiCallException(response.StatusCode, await ProblemOfAsync(response, cancellationToken).ConfigureAwait(false));
        }

        // A success always carries the record; one that does not is not this contract.
        return await response
            .Content
            .ReadFromJsonAsync(type, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new JsonException("The API answered with an empty body.");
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
