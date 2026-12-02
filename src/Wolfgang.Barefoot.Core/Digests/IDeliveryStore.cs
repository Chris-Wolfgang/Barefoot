using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;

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
}
