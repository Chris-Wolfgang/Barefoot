namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The stored digests as the sender sees them (ADR 0006 §1; DESIGN §9): what waits to be sent.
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
}
