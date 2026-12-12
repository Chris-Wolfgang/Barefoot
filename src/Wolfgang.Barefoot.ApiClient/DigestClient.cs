using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// <see cref="IDigestService"/> over HTTP. Every call is signed in, and the API's answers come back as
/// <see cref="ApiCallException"/>.
/// </summary>
/// <remarks>
/// Sending and resending name no version, so the transport sends them again only when they provably
/// never reached the API: a repeat could mail a digest twice.
/// </remarks>
public sealed class DigestClient : IDigestService
{
    private readonly ApiTransport _transport;



    internal DigestClient(ApiTransport transport)
    {
        _transport = transport;
    }



    /// <inheritdoc />
    [Operation("sendDigests")]
    public Task<DigestSendResponse> SendPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "runs/" + runId.ToString() + "/digests/send", body: null, version: null, ContractsJson.Default.DigestSendResponse, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listDigests")]
    public Task<Page<DigestDeliveryResponse>> ListAsync(DigestFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        return ListAtAsync("digests", filter, page, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("listMyDigests")]
    public Task<Page<DigestDeliveryResponse>> ListMineAsync(DigestFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        return ListAtAsync("digests/mine", filter, page, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("getDigest")]
    public Task<DigestContentResponse> GetContentAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return _transport.GetAsync(PathOf(deliveryId), ContractsJson.Default.DigestContentResponse, signedIn: true, cancellationToken);
    }



    /// <inheritdoc />
    [Operation("resendDigest")]
    public Task<DigestDeliveryResponse> ResendAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, PathOf(deliveryId) + "/resend", body: null, version: null, ContractsJson.Default.DigestDeliveryResponse, cancellationToken);
    }



    /// <summary>
    /// Sends every failed delivery again, for an Admin. No Core interface declares it: the API's
    /// endpoint calls the resend service directly.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many were sent and how many failed again.</returns>
    /// <exception cref="ApiCallException">The API answered with a status that is not a success.</exception>
    [Operation("resendFailedDigests")]
    public Task<DigestSendResponse> ResendFailedAsync(CancellationToken cancellationToken)
    {
        return _transport.SendAsync(HttpMethod.Post, "digests/resend-failed", body: null, version: null, ContractsJson.Default.DigestSendResponse, cancellationToken);
    }



    private Task<Page<DigestDeliveryResponse>> ListAtAsync(string route, DigestFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var path = Query.Of
        (
            route,
            [
                ("searchId", filter.SearchId?.ToString()),
                ("from", Query.DateOf(filter.From)),
                ("to", Query.DateOf(filter.To)),
                ("text", filter.Text),
                ("undeliveredOnly", filter.UndeliveredOnly ? "true" : null),
                ("status", filter.Status?.ToString()),
                ("runId", filter.RunId?.ToString()),
                ("ownerId", filter.OwnerId?.ToString()),
                ("address", filter.Address),
                .. Query.PageOf(page),
            ]
        );

        return _transport.GetAsync(path, ContractsJson.Default.PageDigestDeliveryResponse, signedIn: true, cancellationToken);
    }



    private static string PathOf(Guid deliveryId)
    {
        return "digests/" + deliveryId.ToString();
    }
}
