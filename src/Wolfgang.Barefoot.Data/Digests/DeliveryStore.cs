using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Configurations;

namespace Wolfgang.Barefoot.Data.Digests;

/// <summary>
/// The stored digests as the sender sees them, kept in the database (ADR 0006 §1).
/// </summary>
public sealed class DeliveryStore : IDeliveryStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public DeliveryStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<PendingDelivery>> ReadPendingAsync(Guid runId, CancellationToken cancellationToken)
    {
        var pending = await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.RunId == runId)
            .Join
            (
                _context.DigestDeliveries.Where(delivery => delivery.Status == DeliveryStatus.Pending),
                part => part.Id,
                delivery => delivery.MatrixRunId,
                (part, delivery) => new { part.SearchMatrixId, Delivery = delivery }
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // The order is made here because its second key is the address without regard to case,
        // which a database orders by its own collation; a run has few digests.
        return pending
            .OrderBy(row => row.Delivery.CreatedUtc)
            .ThenBy(row => row.Delivery.RecipientAddress, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Delivery.Id)
            .Select
            (
                row => new PendingDelivery
                {
                    Id = row.Delivery.Id,
                    SearchId = row.SearchMatrixId,
                    Address = row.Delivery.RecipientAddress,
                    Subject = row.Delivery.Subject,
                    HtmlBody = row.Delivery.HtmlBody,
                    TextBody = row.Delivery.TextBody,
                }
            )
            .ToList();
    }



    /// <inheritdoc />
    public async Task<bool> RecordSentAsync(Guid deliveryId, DateTimeOffset sentUtc, CancellationToken cancellationToken)
    {
        var delivery = await FindAsync(deliveryId, cancellationToken).ConfigureAwait(false);

        if (delivery is null)
        {
            return false;
        }

        delivery.Status = DeliveryStatus.Sent;
        delivery.AttemptCount++;
        delivery.SentUtc = sentUtc;
        delivery.LastError = null;

        var othersWaiting = await _context
            .DigestDeliveries
            .AnyAsync
            (
                other => other.MatrixRunId == delivery.MatrixRunId
                    && other.Id != delivery.Id
                    && other.Status != DeliveryStatus.Sent,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (!othersWaiting)
        {
            var part = await _context
                .MatrixRuns
                .SingleAsync(matrixRun => matrixRun.Id == delivery.MatrixRunId, cancellationToken)
                .ConfigureAwait(false);

            if (part.Stage < SearchRunStage.Emailed)
            {
                part.Stage = SearchRunStage.Emailed;
            }
        }

        await _context.SaveAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }



    /// <inheritdoc />
    public async Task<bool> RecordFailedAsync(Guid deliveryId, string error, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        var delivery = await FindAsync(deliveryId, cancellationToken).ConfigureAwait(false);

        if (delivery is null)
        {
            return false;
        }

        if (delivery.Status != DeliveryStatus.Sent)
        {
            delivery.Status = DeliveryStatus.Failed;
        }

        delivery.AttemptCount++;
        delivery.LastError = error.Length > ColumnLengths.ErrorText
            ? error[..ColumnLengths.ErrorText]
            : error;

        await _context.SaveAsync(cancellationToken).ConfigureAwait(false);

        return true;
    }



    /// <inheritdoc />
    public async Task<StoredDelivery?> ReadAsync
    (
        Guid deliveryId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var found = await _context
            .DigestDeliveries
            .AsNoTracking()
            .Where(delivery => delivery.Id == deliveryId)
            .Join
            (
                _context.MatrixRuns,
                delivery => delivery.MatrixRunId,
                part => part.Id,
                (delivery, part) => new { Delivery = delivery, part.RunId, part.SearchMatrixId }
            )
            .Join
            (
                _context.SearchMatrices.Where(visibility.Searches()),
                row => row.SearchMatrixId,
                search => search.Id,
                (row, _) => row
            )
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (found is null)
        {
            return null;
        }

        var delivery = found.Delivery;

        return new StoredDelivery
        (
            new DigestDeliveryResponse
            (
                delivery.Id,
                found.SearchMatrixId,
                found.RunId,
                delivery.RecipientAddress,
                delivery.Subject,
                delivery.Status,
                delivery.AttemptCount,
                delivery.CreatedUtc,
                delivery.SentUtc
            ),
            delivery.HtmlBody,
            delivery.TextBody
        );
    }



    /// <inheritdoc />
    public async Task<Page<DigestDeliveryResponse>> ListAsync
    (
        Visibility visibility,
        DigestFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);

        var matching = Matching(visibility, filter);

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of digests in the order they were stored, by the index on
        // digest_delivery (created_utc, id).
        var fetched = await FromCursor(matching, query)
            .Take(query.Size + 1)
            .Select
            (
                row => new DigestDeliveryResponse
                (
                    row.Delivery.Id,
                    row.SearchId,
                    row.RunId,
                    row.Delivery.RecipientAddress,
                    row.Delivery.Subject,
                    row.Delivery.Status,
                    row.Delivery.AttemptCount,
                    row.Delivery.CreatedUtc,
                    row.Delivery.SentUtc
                )
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            fetched,
            total,
            delivery => (DigestLists.SortValueOf(delivery.CreatedUtc), delivery.Id)
        );
    }



    /// <summary>
    /// The rows from the cursor onwards in the direction to fetch: the order of the list, or its
    /// reverse for a page that lies before the cursor. Two digests stored at the same instant are
    /// told apart by their id, in the same direction.
    /// </summary>
    /// <exception cref="ArgumentException">The cursor does not carry an instant.</exception>
    private static IQueryable<Listed> FromCursor(IQueryable<Listed> rows, PageQuery query)
    {
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);

        if (cursor is not null)
        {
            var at = DigestLists.TryReadSortValue(cursor.SortValue, out var instant)
                ? instant
                : throw new ArgumentException("The cursor does not carry an instant.", nameof(query));
            var id = cursor.RowId;

            rows = ascending
                ? rows.Where(row => row.Delivery.CreatedUtc > at || (row.Delivery.CreatedUtc == at && row.Delivery.Id > id))
                : rows.Where(row => row.Delivery.CreatedUtc < at || (row.Delivery.CreatedUtc == at && row.Delivery.Id < id));
        }

        return ascending
            ? rows
                .OrderBy(row => row.Delivery.CreatedUtc)
                .ThenBy(row => row.Delivery.Id)
            : rows
                .OrderByDescending(row => row.Delivery.CreatedUtc)
                .ThenByDescending(row => row.Delivery.Id);
    }



    /// <summary>
    /// The digests the caller may see, narrowed by the filter, each with its run and its search.
    /// </summary>
    private IQueryable<Listed> Matching(Visibility visibility, DigestFilter filter)
    {
        var matching = _context
            .DigestDeliveries
            .AsNoTracking()
            .Join
            (
                _context.MatrixRuns,
                delivery => delivery.MatrixRunId,
                part => part.Id,
                (delivery, part) => new { Delivery = delivery, part.RunId, part.SearchMatrixId }
            )
            .Join
            (
                _context.SearchMatrices.Where(visibility.Searches()),
                row => row.SearchMatrixId,
                search => search.Id,
                (row, search) => new Listed { Delivery = row.Delivery, RunId = row.RunId, SearchId = row.SearchMatrixId, OwnerId = search.OwnerId }
            );

        if (filter.SearchId is { } searchId)
        {
            matching = matching.Where(row => row.SearchId == searchId);
        }

        if (filter.From is { } from)
        {
            var start = StartOf(from);
            matching = matching.Where(row => row.Delivery.CreatedUtc >= start);
        }

        // The last day is kept whole: the list ends where the day after it starts.
        if (filter.To is { } to && to < DateOnly.MaxValue)
        {
            var end = StartOf(to.AddDays(1));
            matching = matching.Where(row => row.Delivery.CreatedUtc < end);
        }

        matching = ByWhoAndWhere(matching, filter);

        if (string.IsNullOrWhiteSpace(filter.Text))
        {
            return matching;
        }

        // Case is ignored. Both sides are made upper case, so that a database with a binary
        // collation finds the same digests as one that ignores case.
        var text = filter
            .Text
            .Trim()
            .ToUpperInvariant();

        return matching.Where
        (
            row => row.Delivery.Subject.ToUpper().Contains(text)
                || row.Delivery.TextBody.ToUpper().Contains(text)
        );
    }



    /// <summary>
    /// The rows narrowed by status (undelivered, or one status), run, owner and address (DESIGN §12, Deliveries; Barefoot#119).
    /// </summary>
    private static IQueryable<Listed> ByWhoAndWhere(IQueryable<Listed> matching, DigestFilter filter)
    {
        if (filter.UndeliveredOnly)
        {
            matching = matching.Where(row => row.Delivery.Status != DeliveryStatus.Sent);
        }

        if (filter.Status is { } status)
        {
            matching = matching.Where(row => row.Delivery.Status == status);
        }

        if (filter.RunId is { } runId)
        {
            matching = matching.Where(row => row.RunId == runId);
        }

        if (filter.OwnerId is { } ownerId)
        {
            matching = matching.Where(row => row.OwnerId == ownerId);
        }

        // Case is ignored, as for the text: both sides are made upper case.
        if (!string.IsNullOrWhiteSpace(filter.Address))
        {
            var address = filter
                .Address
                .Trim()
                .ToUpperInvariant();
            matching = matching.Where(row => row.Delivery.RecipientAddress.ToUpper() == address);
        }

        return matching;
    }



    private static DateTimeOffset StartOf(DateOnly day)
    {
        return new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    }



    private Task<DigestDelivery?> FindAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return _context
            .DigestDeliveries
            .SingleOrDefaultAsync(delivery => delivery.Id == deliveryId, cancellationToken);
    }



    /// <summary>
    /// A digest as the lists read it: the delivery, with the run it reports and the search it is for.
    /// </summary>
    private sealed class Listed
    {
        public required DigestDelivery Delivery { get; init; }

        public required Guid RunId { get; init; }

        public required Guid SearchId { get; init; }

        public required Guid OwnerId { get; init; }
    }



    /// <inheritdoc />
    public async Task<IReadOnlyList<Guid>> ReadFailedAsync(CancellationToken cancellationToken)
    {
        return await _context
            .DigestDeliveries
            .AsNoTracking()
            .Where(delivery => delivery.Status == DeliveryStatus.Failed)
            .OrderBy(delivery => delivery.CreatedUtc)
            .ThenBy(delivery => delivery.Id)
            .Select(delivery => delivery.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
