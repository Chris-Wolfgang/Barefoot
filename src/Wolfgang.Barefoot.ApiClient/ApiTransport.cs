using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Concurrency;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Sends the calls of every client under the version prefix, signs them in when the operation
/// needs a caller, names the version a change is made at, sends again what <see cref="RetryPolicy"/>
/// allows, and turns an answer that is not a success into <see cref="ApiCallException"/>.
/// </summary>
internal sealed class ApiTransport
{
    /// <summary>The prefix every route lives under, relative to the API's address (ADR 0010 §3).</summary>
    internal const string RoutePrefix = "api/" + ContractVersion.Name + "/";

    private readonly HttpClient _http;

    private readonly ITokenProvider _tokens;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the transport.
    /// </summary>
    /// <param name="http">The client, whose base address is the API's root.</param>
    /// <param name="tokens">Hands out the bearer token of a call that needs a caller.</param>
    /// <param name="clock">Times the waits between two sends of a call.</param>
    internal ApiTransport(HttpClient http, ITokenProvider tokens, TimeProvider clock)
    {
        _http = http;
        _tokens = tokens;
        _clock = clock;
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
    internal Task<T> GetAsync<T>(string path, JsonTypeInfo<T> type, bool signedIn, CancellationToken cancellationToken)
    {
        return ReadAsync(() => new HttpRequestMessage(HttpMethod.Get, RoutePrefix + path), type, signedIn, repeatSafe: true, cancellationToken);
    }



    /// <summary>
    /// Reads one record with an anonymous <c>GET</c> of a route at the API's root, outside the version
    /// prefix: <c>version</c> and <c>readiness</c> (ADR 0017 §10).
    /// </summary>
    /// <typeparam name="T">The record the operation answers with.</typeparam>
    /// <param name="path">The route below the API's root, such as <c>version</c>.</param>
    /// <param name="type">How the record is read; from <see cref="ContractsJson"/>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">A success came with no record.</exception>
    internal Task<T> GetAtRootAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        return ReadAsync(() => new HttpRequestMessage(HttpMethod.Get, path), type, signedIn: false, repeatSafe: true, cancellationToken);
    }



    /// <summary>
    /// Reads a signed-in <c>GET</c> whose operation answers <c>204</c> when there is nothing to read.
    /// </summary>
    /// <typeparam name="T">The record the operation answers.</typeparam>
    /// <param name="path">The route after the version prefix.</param>
    /// <param name="type">How to read the record.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The record, or <see langword="null"/> when the API answered <c>204</c>.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">Any other success carried no record.</exception>
    internal Task<T?> GetOrNoneAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancellationToken)
        where T : class
    {
        return ReadOrNoneAsync(() => new HttpRequestMessage(HttpMethod.Get, RoutePrefix + path), type, repeatSafe: true, cancellationToken);
    }



    /// <summary>
    /// Sends a change as the caller whose operation answers <c>204</c> when there is nothing to hand
    /// back, such as a claim when no work is left. It names no version, so it is sent again only when
    /// it provably never arrived.
    /// </summary>
    /// <typeparam name="T">The record the operation answers.</typeparam>
    /// <param name="method">The method.</param>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="body">Makes the request's body, once for each send; <see langword="null"/> for none.</param>
    /// <param name="type">How to read the record.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The record, or <see langword="null"/> when the API answered <c>204</c>.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">Any other success carried no record.</exception>
    internal Task<T?> SendOrNoneAsync<T>(HttpMethod method, string path, Func<HttpContent>? body, JsonTypeInfo<T> type, CancellationToken cancellationToken)
        where T : class
    {
        return ReadOrNoneAsync(() => Change(method, path, body?.Invoke(), version: null), type, repeatSafe: false, cancellationToken);
    }



    /// <summary>
    /// Sends a change as the caller and reads the record the API answers with.
    /// </summary>
    /// <typeparam name="T">The record the operation answers with.</typeparam>
    /// <param name="method">The method: <c>POST</c> or <c>PUT</c>.</param>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="body">Makes the request's body, once for each send; <see langword="null"/> for none.</param>
    /// <param name="version">
    /// The version the change is made at, sent as <c>If-Match</c>; <see langword="null"/> for a create,
    /// which is sent again only when it provably never arrived.
    /// </param>
    /// <param name="type">How the answer is read; from <see cref="ContractsJson"/>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    /// <exception cref="JsonException">A success came with no record.</exception>
    internal Task<T> SendAsync<T>
    (
        HttpMethod method,
        string path,
        Func<HttpContent>? body,
        long? version,
        JsonTypeInfo<T> type,
        CancellationToken cancellationToken
    )
    {
        return ReadAsync(() => Change(method, path, body?.Invoke(), version), type, signedIn: true, repeatSafe: version is not null, cancellationToken);
    }



    /// <summary>
    /// Sends a change as the caller that the API answers with no body, such as a <c>DELETE</c>.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="body">Makes the request's body, once for each send; <see langword="null"/> for none.</param>
    /// <param name="version">
    /// The version the change is made at, sent as <c>If-Match</c>; <see langword="null"/> for a change
    /// that names none, which is sent again only when it provably never arrived.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    internal async Task SendAsync(HttpMethod method, string path, Func<HttpContent>? body, long? version, CancellationToken cancellationToken)
    {
        using var response = await ExchangeAsync(() => Change(method, path, body?.Invoke(), version), signedIn: true, repeatSafe: version is not null, cancellationToken).ConfigureAwait(false);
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



    private async Task<T> ReadAsync<T>(Func<HttpRequestMessage> request, JsonTypeInfo<T> type, bool signedIn, bool repeatSafe, CancellationToken cancellationToken)
    {
        using var response = await ExchangeAsync(request, signedIn, repeatSafe, cancellationToken).ConfigureAwait(false);

        // A success always carries the record; one that does not is not this contract.
        return await response
            .Content
            .ReadFromJsonAsync(type, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new JsonException("The API answered with an empty body.");
    }



    private async Task<T?> ReadOrNoneAsync<T>(Func<HttpRequestMessage> request, JsonTypeInfo<T> type, bool repeatSafe, CancellationToken cancellationToken)
        where T : class
    {
        using var response = await ExchangeAsync(request, signedIn: true, repeatSafe, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return null;
        }

        return await response
            .Content
            .ReadFromJsonAsync(type, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new JsonException("The API answered with an empty body.");
    }



    /// <summary>
    /// Sends the request, signed in when asked, and answers the response when it is a success. A
    /// failure <see cref="RetryPolicy"/> allows is sent again, with a new request, after a wait.
    /// </summary>
    /// <param name="request">Makes the request, once for each send: a request is sent only once.</param>
    /// <param name="signedIn">Whether the operation needs a caller.</param>
    /// <param name="repeatSafe">Whether the call may be sent again when it may have arrived.</param>
    /// <param name="cancellationToken">Stops the call, between sends as well.</param>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    private async Task<HttpResponseMessage> ExchangeAsync(Func<HttpRequestMessage> request, bool signedIn, bool repeatSafe, CancellationToken cancellationToken)
    {
        var retry = 0;

        while (true)
        {
            retry++;
            var more = retry <= RetryPolicy.MaxRetryCount;
            using var sent = request();

            if (signedIn)
            {
                var token = await _tokens
                    .GetTokenAsync(cancellationToken)
                    .ConfigureAwait(false);
                sent.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            HttpResponseMessage response;

            try
            {
                response = await _http
                    .SendAsync(sent, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (HttpRequestException failure) when (more && (repeatSafe || RetryPolicy.NeverArrived(failure)))
            {
                await WaitAsync(retry, cancellationToken).ConfigureAwait(false);

                continue;
            }
            catch (OperationCanceledException) when (more && repeatSafe && !cancellationToken.IsCancellationRequested)
            {
                // The client's own timeout, not the caller stopping the call.
                await WaitAsync(retry, cancellationToken).ConfigureAwait(false);

                continue;
            }

            if (response.IsSuccessStatusCode)
            {
                return response;
            }

            using (response)
            {
                var problem = await ProblemOfAsync(response, cancellationToken).ConfigureAwait(false);

                var passes = RetryPolicy.IsPassingReadiness(response.StatusCode, problem)
                    || (repeatSafe && RetryPolicy.IsGatewayAnswer(response.StatusCode, problem));

                if (!more || !passes)
                {
                    throw new ApiCallException(response.StatusCode, problem, response.Headers.RetryAfter?.Date);
                }
            }

            await WaitAsync(retry, cancellationToken).ConfigureAwait(false);
        }
    }



    private Task WaitAsync(int retry, CancellationToken cancellationToken)
    {
        return Task.Delay(RetryPolicy.DelayBefore(retry), _clock, cancellationToken);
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
