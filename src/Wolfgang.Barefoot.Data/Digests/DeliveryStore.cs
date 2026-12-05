using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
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

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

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

        await _context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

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



    private Task<DigestDelivery?> FindAsync(Guid deliveryId, CancellationToken cancellationToken)
    {
        return _context
            .DigestDeliveries
            .SingleOrDefaultAsync(delivery => delivery.Id == deliveryId, cancellationToken);
    }
}
