using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The stored digests as the sender sees them (ADR 0006 §1; DESIGN §9): what waits to be
/// sent, and how sending each went.
/// </summary>
public interface IDeliveryStore
{
    /// <summary>
    /// Every digest of a run that waits to be sent, oldest first. A digest that was sent, or whose
    /// sending failed, is not among them. Empty when the run has none or is not known.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<PendingDelivery>> ReadPendingAsync(Guid runId, CancellationToken cancellationToken);



    /// <summary>
    /// Records that a digest was mailed: it is sent, with one more attempt and no error. When every
    /// digest of its search in the run is sent, the search moves to
    /// <see cref="SearchRunStage.Emailed"/>.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <param name="sentUtc">When it was mailed.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether there is such a delivery.</returns>
    Task<bool> RecordSentAsync(Guid deliveryId, DateTimeOffset sentUtc, CancellationToken cancellationToken);



    /// <summary>
    /// Records that mailing a digest failed: one more attempt, and the error. A digest that was
    /// never sent is failed from then on; one that was sent before stays sent.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <param name="error">What went wrong, for the Admin. Text over the stored length is cut off.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether there is such a delivery.</returns>
    Task<bool> RecordFailedAsync(Guid deliveryId, string error, CancellationToken cancellationToken);



    /// <summary>
    /// One stored digest, when the caller may see it: a digest belongs to the owner of its search.
    /// <see langword="null"/> when there is no such delivery or the caller may not see it; the two
    /// are not told apart.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <param name="visibility">Whose digests the caller may see.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<StoredDelivery?> ReadAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// One page of the stored digests the caller may see, one row per address, without their
    /// bodies (ADR 0006 §5). A digest belongs to the owner of its search. The page is ordered by
    /// <see cref="DigestLists.Created"/> and then by the delivery's id, both in the direction of
    /// the sort.
    /// </summary>
    /// <param name="visibility">Whose digests the caller may see.</param>
    /// <param name="filter">
    /// What to narrow the list to: one search; a first and a last day, in UTC, on which the digest
    /// was stored; text that the subject or the plain-text body contains, whatever its case; or
    /// only the digests that were not sent (pending or failed).
    /// </param>
    /// <param name="query">
    /// Which page, read by <see cref="DigestLists.TryResolve(PageRequest, string, out PageQuery?)"/>: its cursor, when there is one,
    /// carries an instant.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<DigestDeliveryResponse>> ListAsync
    (
        Visibility visibility,
        DigestFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// The deliveries that failed, over every owner, oldest first: what "retry all failed" mails
    /// again (DESIGN §12, Deliveries; Barefoot#119).
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<Guid>> ReadFailedAsync(CancellationToken cancellationToken);
}
