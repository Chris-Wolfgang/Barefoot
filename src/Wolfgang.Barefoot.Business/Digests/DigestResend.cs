using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.Core.Settings;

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

    private readonly DeliveryIssues _issues;

    private readonly ISettings? _settings;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored digests.</param>
    /// <param name="client">The mail client.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="issues">Tells an owner that a digest was not delivered.</param>
    /// <param name="settings">
    /// The settings, for the sender's name (<see cref="DigestSettings.SenderDisplayName"/>); with none,
    /// mail goes out under the bare sender address.
    /// </param>
    public DigestResend
    (
        IDeliveryStore store,
        ISmtpClient client,
        TimeProvider clock,
        DeliveryIssues issues,
        ISettings? settings = null
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(issues);

        _store = store;
        _client = client;
        _clock = clock;
        _issues = issues;
        _settings = settings;
    }



    /// <summary>
    /// Mails the stored digest again and says where the delivery stands afterwards. A message the
    /// server does not accept is recorded on the delivery, not thrown, and raises an issue for the
    /// owner of the search; a message that is accepted puts that issue right.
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
        var senderName = await SenderDisplayNameAsync(cancellationToken).ConfigureAwait(false);

        var mail = new OutgoingMail
        (
            stored.Delivery.RecipientAddress,
            stored.Delivery.Subject,
            stored.HtmlBody,
            stored.TextBody,
            senderName
        );

        var outcome = await _client.SendAsync(mail, cancellationToken).ConfigureAwait(false);
        var now = _clock.GetUtcNow();

        // The message has gone out or been refused. What happened is recorded even when the call is
        // cancelled now, so that the delivery says what was done, and so is the owner's issue: nothing
        // waits to be sent again that could make it up later (Barefoot#892).
        if (outcome.Error is { } error)
        {
            await _store.RecordFailedAsync(deliveryId, error, CancellationToken.None).ConfigureAwait(false);
            await _issues.FailedAsync(stored.Delivery.SearchId, now, CancellationToken.None).ConfigureAwait(false);
        }
        else
        {
            await _store.RecordSentAsync(deliveryId, now, CancellationToken.None).ConfigureAwait(false);
            await _issues.DeliveredAsync(stored.Delivery.SearchId, now, CancellationToken.None).ConfigureAwait(false);
        }

        var after = await ReadAsync(deliveryId, visibility, cancellationToken).ConfigureAwait(false);

        return after.Delivery;
    }



    /// <summary>
    /// Mails every failed digest again, over every owner, oldest first, and counts how each went
    /// (DESIGN §12, Deliveries: retry all failed; Barefoot#119). It is for an Admin: it does not
    /// narrow what it reads to the caller.
    /// </summary>
    /// <param name="cancellationToken">Stops the call between digests.</param>
    /// <returns>How many went out and how many failed again.</returns>
    public async Task<DigestSendResponse> ResendFailedAsync(CancellationToken cancellationToken)
    {
        var failed = await _store.ReadFailedAsync(cancellationToken).ConfigureAwait(false);

        var sent = 0;

        foreach (var deliveryId in failed)
        {
            var delivery = await ResendAsync(deliveryId, Visibility.EveryOwner, cancellationToken).ConfigureAwait(false);

            if (delivery.Status == DeliveryStatus.Sent)
            {
                sent++;
            }
        }

        return new DigestSendResponse(sent, failed.Count - sent);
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



    /// <summary>
    /// The name the mail goes out under, read once per send so that every message of it carries
    /// the same one.
    /// </summary>
    private async ValueTask<string?> SenderDisplayNameAsync(CancellationToken cancellationToken)
    {
        return _settings is null
            ? null
            : await _settings.GetAsync(DigestSettings.SenderDisplayName, cancellationToken).ConfigureAwait(false);
    }
}
