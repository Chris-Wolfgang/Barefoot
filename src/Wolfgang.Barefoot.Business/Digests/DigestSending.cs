using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Mail;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Mails the stored digests of a run (ADR 0006 §1; DESIGN §9): the last step of the job, after the
/// run is known to be good. The stored body is exactly what is mailed, one message per recipient.
/// </summary>
public sealed class DigestSending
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
    public DigestSending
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
    /// Mails every digest of the run that waits to be sent, oldest first, and records for each
    /// whether it was sent or failed. One failure does not stop the others. Safe to repeat: a
    /// repeat finds nothing waiting.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many were sent and how many failed.</returns>
    public async Task<DigestSendResponse> SendPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        var pending = await _store.ReadPendingAsync(runId, cancellationToken).ConfigureAwait(false);
        var sentCount = 0;
        var failedCount = 0;

        foreach (var delivery in pending)
        {
            var mail = new OutgoingMail
            (
                delivery.Address,
                delivery.Subject,
                delivery.HtmlBody,
                delivery.TextBody
            );

            var outcome = await _client.SendAsync(mail, cancellationToken).ConfigureAwait(false);

            if (outcome.Error is { } error)
            {
                await _store.RecordFailedAsync(delivery.Id, error, cancellationToken).ConfigureAwait(false);
                failedCount++;
            }
            else
            {
                await _store.RecordSentAsync(delivery.Id, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
                sentCount++;
            }
        }

        return new DigestSendResponse(sentCount, failedCount);
    }
}
