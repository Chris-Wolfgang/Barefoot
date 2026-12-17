using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Stored digests as the sender sees them, held in memory, for tests of the service that sends
/// them. Like the real store, a digest that was sent stays sent when a later attempt fails, the
/// digests that wait are read oldest first, and an error over the stored length is cut off. It
/// keeps no stage of a search.
/// </summary>
public sealed class InMemoryDeliveryStore : IDeliveryStore
{
    /// <summary>
    /// The most characters of an error that are kept, as the column of the real store holds
    /// (<c>ColumnLengths.ErrorText</c> in <c>Data</c>, which the kit does not reference).
    /// </summary>
    public const int MaxErrorLength = 2000;

    private readonly List<Held> _held = [];



    /// <summary>
    /// Adds a digest of a run that waits to be sent, built at the Unix epoch and owned by nobody.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="delivery">The digest.</param>
    public void Hold(Guid runId, PendingDelivery delivery)
    {
        Hold(runId, delivery, ownerId: Guid.Empty, createdUtc: DateTimeOffset.UnixEpoch);
    }



    /// <summary>
    /// Adds a digest of a run that waits to be sent, saying whose search it is for and when it was
    /// built.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="delivery">The digest.</param>
    /// <param name="ownerId">The owner of the digest's search.</param>
    /// <param name="createdUtc">When the digest was built.</param>
    public void Hold
    (
        Guid runId,
        PendingDelivery delivery,
        Guid ownerId,
        DateTimeOffset createdUtc
    )
    {
        ArgumentNullException.ThrowIfNull(delivery);

        _held.Add(new Held(runId, delivery, ownerId, createdUtc));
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
    /// <remarks>
    /// Oldest first as the real store orders them: by when the digest was built, then by address
    /// whatever its case, then by id.
    /// </remarks>
    public Task<IReadOnlyList<PendingDelivery>> ReadPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<PendingDelivery> pending = _held
            .Where(held => held.RunId == runId && held.Status == DeliveryStatus.Pending)
            .OrderBy(held => held.CreatedUtc)
            .ThenBy(held => held.Delivery.Address, StringComparer.OrdinalIgnoreCase)
            .ThenBy(held => held.Delivery.Id)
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
    /// <remarks>An error over <see cref="MaxErrorLength"/> characters is cut off there.</remarks>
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
        // Stryker disable once Equality : an error exactly MaxErrorLength long cut off at MaxErrorLength is the same text, so >= stores what > stores.
        found.Error = error.Length > MaxErrorLength
            ? error[..MaxErrorLength]
            : error;

        return Task.FromResult(true);
    }



    /// <inheritdoc />
    public Task<StoredDelivery?> ReadAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var found = _held.Find(held => held.Delivery.Id == deliveryId && visibility.Sees(held.OwnerId));

        if (found is null)
        {
            return Task.FromResult<StoredDelivery?>(null);
        }

        return Task.FromResult<StoredDelivery?>
        (
            new StoredDelivery
            (
                found.Response,
                found.Delivery.HtmlBody,
                found.Delivery.TextBody
            )
        );
    }



    /// <inheritdoc />
    /// <remarks>
    /// Like the real store: by when the digest was built, then by id, in the direction of the
    /// sort; the days are UTC days, and text is found in the subject or the plain-text body
    /// whatever its case.
    /// </remarks>
    /// <exception cref="ArgumentException">The cursor does not carry an instant.</exception>
    public Task<Page<DigestDeliveryResponse>> ListAsync
    (
        Visibility visibility,
        DigestFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = _held
            .Where(held => visibility.Sees(held.OwnerId) && Matches(filter, held))
            .ToList();
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        IEnumerable<Held> rows = matching;

        if (cursor is not null)
        {
            if (!DigestLists.TryReadSortValue(cursor.SortValue, out var at))
            {
                throw new ArgumentException("The cursor does not carry an instant.", nameof(query));
            }

            var sign = ascending ? 1 : -1;

            rows = rows.Where
            (
                held => Math.Sign(held.CreatedUtc.CompareTo(at)) == sign
                    || (held.CreatedUtc == at && Math.Sign(held.Delivery.Id.CompareTo(cursor.RowId)) == sign)
            );
        }

        var ordered = ascending
            ? rows
                .OrderBy(held => held.CreatedUtc)
                .ThenBy(held => held.Delivery.Id)
            : rows
                .OrderByDescending(held => held.CreatedUtc)
                .ThenByDescending(held => held.Delivery.Id);

        var page = PageSlice.Of
        (
            query,
            ordered
                .Take(query.Size + 1)
                .Select(held => held.Response)
                .ToList(),
            matching.Count,
            response => (DigestLists.SortValueOf(response.CreatedUtc), response.Id)
        );

        return Task.FromResult(page);
    }



    /// <summary>
    /// Whether a held digest is one the filter keeps.
    /// </summary>
    private static bool Matches(DigestFilter filter, Held held)
    {
        var day = DateOnly.FromDateTime(held.CreatedUtc.UtcDateTime);
        var text = filter.Text?.Trim();

        return (filter.SearchId is not { } searchId || held.Delivery.SearchId == searchId)
            && (filter.From is not { } from || day >= from)
            && (filter.To is not { } to || day <= to)
            && (!filter.UndeliveredOnly || held.Status != DeliveryStatus.Sent)
            && (filter.Status is not { } status || held.Status == status)
            && (filter.RunId is not { } runId || held.RunId == runId)
            && (filter.OwnerId is not { } ownerId || held.OwnerId == ownerId)
            && (string.IsNullOrWhiteSpace(filter.Address)
                || string.Equals(held.Delivery.Address, filter.Address.Trim(), StringComparison.OrdinalIgnoreCase))
            && (string.IsNullOrEmpty(text)
                || held.Delivery.Subject.Contains(text, StringComparison.OrdinalIgnoreCase)
                || held.Delivery.TextBody.Contains(text, StringComparison.OrdinalIgnoreCase));
    }



    private Held Find(Guid deliveryId)
    {
        return _held.Find(held => held.Delivery.Id == deliveryId)
            ?? throw new InvalidOperationException($"There is no delivery {deliveryId}.");
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<Guid>> ReadFailedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<Guid> failed =
        [
            .. _held
                .Where(held => held.Status == DeliveryStatus.Failed)
                .OrderBy(held => held.CreatedUtc)
                .ThenBy(held => held.Delivery.Id)
                .Select(held => held.Delivery.Id),
        ];

        return Task.FromResult(failed);
    }



    /// <summary>
    /// One held digest and where it stands.
    /// </summary>
    private sealed class Held
    {
        public Held
        (
            Guid runId,
            PendingDelivery delivery,
            Guid ownerId,
            DateTimeOffset createdUtc
        )
        {
            RunId = runId;
            Delivery = delivery;
            OwnerId = ownerId;
            CreatedUtc = createdUtc;
        }



        public Guid RunId { get; }

        public PendingDelivery Delivery { get; }

        public Guid OwnerId { get; }

        public DateTimeOffset CreatedUtc { get; }

        public DeliveryStatus Status { get; set; }

        public int AttemptCount { get; set; }

        public string? Error { get; set; }

        public DateTimeOffset? SentUtc { get; set; }

        public DigestDeliveryResponse Response => new
        (
            Delivery.Id,
            Delivery.SearchId,
            RunId,
            Delivery.Address,
            Delivery.Subject,
            Status,
            AttemptCount,
            CreatedUtc,
            SentUtc
        );
    }
}
