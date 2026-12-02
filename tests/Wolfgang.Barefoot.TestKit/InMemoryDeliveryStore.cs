using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Stored digests as the sender sees them, held in memory, for tests of the service that sends
/// them. Like the real store, a digest that was sent stays sent when a later attempt fails. It
/// keeps no stage of a search.
/// </summary>
public sealed class InMemoryDeliveryStore : IDeliveryStore
{
    private readonly List<Held> _held = [];



    /// <summary>
    /// Adds a digest of a run that waits to be sent.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="delivery">The digest.</param>
    public void Hold(Guid runId, PendingDelivery delivery)
    {
        ArgumentNullException.ThrowIfNull(delivery);

        _held.Add(new Held(runId, delivery));
    }



    /// <summary>
    /// Where a delivery stands.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <exception cref="InvalidOperationException">There is no such delivery.</exception>
    public DeliveryStatus StatusOf(Guid deliveryId)
    {
        return Find(deliveryId).Status;
    }



    /// <summary>
    /// How often sending a delivery was tried.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <exception cref="InvalidOperationException">There is no such delivery.</exception>
    public int AttemptCountOf(Guid deliveryId)
    {
        return Find(deliveryId).AttemptCount;
    }



    /// <summary>
    /// The error of a delivery's last attempt, or <see langword="null"/> when it has none.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <exception cref="InvalidOperationException">There is no such delivery.</exception>
    public string? ErrorOf(Guid deliveryId)
    {
        return Find(deliveryId).Error;
    }



    /// <summary>
    /// When a delivery was mailed, or <see langword="null"/> when it was not.
    /// </summary>
    /// <param name="deliveryId">The delivery.</param>
    /// <exception cref="InvalidOperationException">There is no such delivery.</exception>
    public DateTimeOffset? SentUtcOf(Guid deliveryId)
    {
        return Find(deliveryId).SentUtc;
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<PendingDelivery>> ReadPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<PendingDelivery> pending = _held
            .Where(held => held.RunId == runId && held.Status == DeliveryStatus.Pending)
            .Select(held => held.Delivery)
            .ToList();

        return Task.FromResult(pending);
    }



    /// <inheritdoc />
    public Task<bool> RecordSentAsync(Guid deliveryId, DateTimeOffset sentUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (_held.Find(held => held.Delivery.Id == deliveryId) is not { } found)
        {
            return Task.FromResult(false);
        }

        found.Status = DeliveryStatus.Sent;
        found.AttemptCount++;
        found.SentUtc = sentUtc;
        found.Error = null;

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    public Task<bool> RecordFailedAsync(Guid deliveryId, string error, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        cancellationToken.ThrowIfCancellationRequested();

        if (_held.Find(held => held.Delivery.Id == deliveryId) is not { } found)
        {
            return Task.FromResult(false);
        }

        if (found.Status != DeliveryStatus.Sent)
        {
            found.Status = DeliveryStatus.Failed;
        }

        found.AttemptCount++;
        found.Error = error;

        return Task.FromResult(true);
    }



    private Held Find(Guid deliveryId)
    {
        return _held.Find(held => held.Delivery.Id == deliveryId)
            ?? throw new InvalidOperationException($"There is no delivery {deliveryId}.");
    }



    /// <summary>
    /// One held digest and where it stands.
    /// </summary>
    private sealed class Held
    {
        public Held(Guid runId, PendingDelivery delivery)
        {
            RunId = runId;
            Delivery = delivery;
        }



        public Guid RunId { get; }

        public PendingDelivery Delivery { get; }

        public DeliveryStatus Status { get; set; }

        public int AttemptCount { get; set; }

        public string? Error { get; set; }

        public DateTimeOffset? SentUtc { get; set; }
    }
}
