using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Mail;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// Mails the stored digests of a run (ADR 0006 §1; DESIGN §9): the last step of the job, after the
/// run is known to be good. The stored body is exactly what is mailed, one message per recipient.
/// </summary>
public sealed class DigestSending
{
    /// <summary>How many digests of one send must fail, with none delivered, to tell the Admins.</summary>
    internal const int AllFailedThreshold = 2;

    private readonly IDeliveryStore _store;

    private readonly ISmtpClient _client;

    private readonly TimeProvider _clock;

    private readonly IRunStore _runs;

    private readonly RunEnding _ending;

    private readonly DeliveryIssues _issues;

    private readonly ISettings? _settings;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored digests.</param>
    /// <param name="client">The mail client.</param>
    /// <param name="clock">The clock.</param>
    /// <param name="runs">The runs.</param>
    /// <param name="ending">Finishes a run that was left in progress.</param>
    /// <param name="issues">Tells an owner that a digest was not delivered.</param>
    /// <param name="settings">
    /// The settings, for the sender's name (<see cref="DigestSettings.SenderDisplayName"/>); with none,
    /// mail goes out under the bare sender address.
    /// </param>
    public DigestSending
    (
        IDeliveryStore store,
        ISmtpClient client,
        TimeProvider clock,
        IRunStore runs,
        RunEnding ending,
        DeliveryIssues issues,
        ISettings? settings = null
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(ending);
        ArgumentNullException.ThrowIfNull(issues);

        _store = store;
        _client = client;
        _clock = clock;
        _runs = runs;
        _ending = ending;
        _issues = issues;
        _settings = settings;
    }



    /// <summary>
    /// Mails every digest of the run that waits to be sent, oldest first, and records for each
    /// whether it was sent or failed. One failure does not stop the others. Safe to repeat: a
    /// repeat finds nothing waiting. A search with a digest that failed has an issue raised for its
    /// owner; one whose digests all went out has that issue put right, even when the call is cancelled
    /// or fails part way, for the digests recorded by then. A run that is still in progress when its digests have gone
    /// out is finished here, with the outcome its work gives it: mailing is the last step of a
    /// run, so nothing is left that could finish it (Barefoot#80).
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many were sent and how many failed.</returns>
    public async Task<DigestSendResponse> SendPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        var pending = await _store.ReadPendingAsync(runId, cancellationToken).ConfigureAwait(false);
        var sentCount = 0;
        var failedCount = 0;
        var failedSearches = new HashSet<Guid>();
        var sentSearches = new HashSet<Guid>();
        var senderName = await SenderDisplayNameAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            foreach (var delivery in pending)
            {
                var mail = new OutgoingMail
                (
                    delivery.Address,
                    delivery.Subject,
                    delivery.HtmlBody,
                    delivery.TextBody,
                    senderName
                );

                var outcome = await _client.SendAsync(mail, cancellationToken).ConfigureAwait(false);

                // The message has gone out or been refused. What happened is recorded even when the call
                // is cancelled now: a delivery left waiting would be mailed a second time.
                if (outcome.Error is { } error)
                {
                    await _store.RecordFailedAsync(delivery.Id, error, CancellationToken.None).ConfigureAwait(false);
                    failedCount++;
                    failedSearches.Add(delivery.SearchId);
                }
                else
                {
                    await _store.RecordSentAsync(delivery.Id, _clock.GetUtcNow(), CancellationToken.None).ConfigureAwait(false);
                    sentCount++;
                    sentSearches.Add(delivery.SearchId);
                }
            }
        }
        finally
        {
            // A recorded delivery no longer waits, so a repeat could not make these up: they are told
            // even when the call is cancelled or a send throws part way (Barefoot#892).
            await TellOwnersAsync(failedSearches, sentSearches, CancellationToken.None).ConfigureAwait(false);
            await TellAdminsAsync(sentCount, failedCount, CancellationToken.None).ConfigureAwait(false);
        }

        await FinishIfLeftInProgressAsync(runId, cancellationToken).ConfigureAwait(false);

        return new DigestSendResponse(sentCount, failedCount);
    }



    /// <summary>
    /// One issue per search with a digest that failed. A search whose digests all went out has its
    /// issue put right; one with both keeps it, because an address of it still got nothing.
    /// </summary>
    private async Task TellOwnersAsync
    (
        HashSet<Guid> failedSearches,
        HashSet<Guid> sentSearches,
        CancellationToken cancellationToken
    )
    {
        var now = _clock.GetUtcNow();

        foreach (var searchId in failedSearches)
        {
            await _issues.FailedAsync(searchId, now, cancellationToken).ConfigureAwait(false);
        }

        foreach (var searchId in sentSearches.Except(failedSearches))
        {
            await _issues.DeliveredAsync(searchId, now, cancellationToken).ConfigureAwait(false);
        }
    }



    /// <summary>
    /// Tells the Admins when every digest of a send failed, which points at the mail rather than at
    /// one address, and takes it back when one is delivered. A send of one digest proves nothing
    /// about the others, so it takes at least <see cref="AllFailedThreshold"/> failures and no
    /// delivery to raise it.
    /// </summary>
    private async Task TellAdminsAsync(int sentCount, int failedCount, CancellationToken cancellationToken)
    {
        if (sentCount > 0)
        {
            await _issues.AnyDeliveredAsync(_clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);

            return;
        }

        if (failedCount >= AllFailedThreshold)
        {
            await _issues.AllFailedAsync(failedCount, _clock.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        }
    }



    /// <summary>
    /// Finishes the run when it is still in progress.
    /// </summary>
    private async Task FinishIfLeftInProgressAsync(Guid runId, CancellationToken cancellationToken)
    {
        var status = await _runs.ReadStatusAsync(runId, cancellationToken).ConfigureAwait(false);

        if (status != RunStatus.InProgress)
        {
            return;
        }

        await _ending.FinishAsync(runId, cancellationToken).ConfigureAwait(false);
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
