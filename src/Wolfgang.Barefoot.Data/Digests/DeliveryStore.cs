using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Digests;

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

        // SQLite cannot order by a DateTimeOffset, so the order is made here; a run has few digests.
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
}
