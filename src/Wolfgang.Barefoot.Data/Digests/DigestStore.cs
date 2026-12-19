using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Data.Digests;

/// <summary>
/// The stored digests in the database (ADR 0006 §1; DESIGN §8).
/// </summary>
public sealed class DigestStore : IDigestStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes a store over a context.
    /// </summary>
    /// <param name="context">The database session to read and write through.</param>
    public DigestStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<SearchRunStage?> ReadStageAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var stages = await _context
            .MatrixRuns
            .AsNoTracking()
            .Where(part => part.RunId == runId && part.SearchMatrixId == searchId)
            .Select(part => part.Stage)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return stages.Count == 0
            ? null
            : stages[0];
    }



    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The search is not part of the run.</exception>
    public async Task<bool> StoreAsync(DigestToStore digest, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(digest);

        var part = await _context
            .MatrixRuns
            .AsNoTracking()
            .SingleOrDefaultAsync
            (
                stored => stored.RunId == digest.RunId && stored.SearchMatrixId == digest.SearchId,
                cancellationToken
            )
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"The search {digest.SearchId} is not part of the run {digest.RunId}.");

        if (part.Stage >= SearchRunStage.Aggregated)
        {
            return false;
        }

        return await _context
            .Database
            .CreateExecutionStrategy()
            .ExecuteAsync(attempt => AggregateAsync(part.Id, digest, attempt), cancellationToken)
            .ConfigureAwait(false);
    }



    /// <inheritdoc />
    /// <remarks>
    /// One statement, so a repeat, or two calls at once, leave the totals of whichever ran last.
    /// </remarks>
    public async Task<bool> StoreTotalsAsync
    (
        Guid runId,
        Guid searchId,
        PartTotals totals,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(totals);

        var changed = await _context
            .MatrixRuns
            .Where(part => part.RunId == runId && part.SearchMatrixId == searchId)
            .ExecuteUpdateAsync
            (
                rows => rows
                    .SetProperty(part => part.CheapestTotalAmount, totals.CheapestTotalAmount)
                    .SetProperty(part => part.ChangeAmount, totals.ChangeAmount)
                    .SetProperty(part => part.TotalsSearchVersion, totals.SearchVersion),
                cancellationToken
            )
            .ConfigureAwait(false);

        return changed > 0;
    }



    /// <summary>
    /// Moves the search to aggregated and stores its deliveries, in one transaction, unless another
    /// call moved it first. The move is one statement that changes the row only while it is not yet
    /// aggregated, so of two calls that both read the earlier stage one changes no row and stores
    /// nothing: nobody is mailed twice.
    /// </summary>
    private async Task<bool> AggregateAsync
    (
        Guid partId,
        DigestToStore digest,
        CancellationToken cancellationToken
    )
    {
        _context.ChangeTracker.Clear();

        var transaction = await _context
            .Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        await using (transaction.ConfigureAwait(false))
        {
            var moved = await _context
                .MatrixRuns
                .Where(stored => stored.Id == partId && stored.Stage < SearchRunStage.Aggregated)
                .ExecuteUpdateAsync(rows => rows.SetProperty(stored => stored.Stage, SearchRunStage.Aggregated), cancellationToken)
                .ConfigureAwait(false);

            if (moved == 0)
            {
                return false;
            }

            AddDeliveries(partId, digest);

            await _context
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);

            await transaction
                .CommitAsync(cancellationToken)
                .ConfigureAwait(false);

            return true;
        }
    }



    private void AddDeliveries(Guid partId, DigestToStore digest)
    {
        _context.DigestDeliveries.AddRange
        (
            digest.Addresses.Select
            (
                address => new DigestDelivery
                {
                    Id = Guid.NewGuid(),
                    MatrixRunId = partId,
                    RecipientUserId = address.UserId,
                    RecipientAddress = address.Address,
                    Subject = digest.Subject,
                    HtmlBody = digest.HtmlBody,
                    TextBody = digest.TextBody,
                    Status = DeliveryStatus.Pending,
                    CreatedUtc = digest.CreatedUtc,
                }
            )
        );
    }
}
