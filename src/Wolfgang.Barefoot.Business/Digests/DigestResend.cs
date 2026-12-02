using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Mails a stored digest again (DESIGN §9; Barefoot#108): unchanged, to the address it already
/// went to, with a further attempt recorded. A user may resend a digest of their own search; an
/// Admin anyone's.
/// </summary>
public sealed class DigestResend
{
    private readonly IDeliveryStore _store;

    private readonly ISmtpClient _client;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored digests.</param>
    /// <param name="client">The mail client.</param>
    /// <param name="clock">The clock.</param>
    public DigestResend
    (
        IDeliveryStore store,
        ISmtpClient client,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _client = client;
        _clock = clock;
    }



    /// <summary>
    /// Mails the stored digest again and says where the delivery stands afterwards. A message the
    /// server does not accept is recorded on the delivery, not thrown.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <param name="visibility">Whose digests the caller may see.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="DigestErrors.NotFound"/>: there is no such digest, or the caller may not see it.
    /// </exception>
    public async Task<DigestDeliveryResponse> ResendAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var stored = await ReadAsync(deliveryId, visibility, cancellationToken).ConfigureAwait(false);

        var mail = new OutgoingMail
        (
            stored.Delivery.RecipientAddress,
            stored.Delivery.Subject,
            stored.HtmlBody,
            stored.TextBody
        );

        var outcome = await _client.SendAsync(mail, cancellationToken).ConfigureAwait(false);

        if (outcome.Error is { } error)
        {
            await _store.RecordFailedAsync(deliveryId, error, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            await _store.RecordSentAsync(deliveryId, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }

        var after = await ReadAsync(deliveryId, visibility, cancellationToken).ConfigureAwait(false);

        return after.Delivery;
    }



    private async Task<StoredDelivery> ReadAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        return await _store.ReadAsync(deliveryId, visibility, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(DigestErrors.NotFound, deliveryId);
    }
}
