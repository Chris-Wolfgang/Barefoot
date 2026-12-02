using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Gives the stored body of a digest (DESIGN §9; Barefoot#107): "my digests" is rendered from
/// exactly what was stored and mailed.
/// </summary>
public sealed class DigestContent
{
    private readonly IDeliveryStore _store;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored digests.</param>
    public DigestContent(IDeliveryStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
    }



    /// <summary>
    /// The stored subject and bodies of one digest.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <param name="visibility">Whose digests the caller may see.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="DigestErrors.NotFound"/>: there is no such digest, or the caller may not see it.
    /// </exception>
    public async Task<DigestContentResponse> GetAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var stored = await _store.ReadAsync(deliveryId, visibility, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(DigestErrors.NotFound, deliveryId);

        return new DigestContentResponse
        (
            stored.Delivery.Id,
            stored.Delivery.Subject,
            stored.HtmlBody,
            stored.TextBody
        );
    }
}
