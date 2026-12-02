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

        Aggregate(part, digest);

        await _context
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return true;
    }



    private void Aggregate(MatrixRun part, DigestToStore digest)
    {
        part.Stage = SearchRunStage.Aggregated;

        _context.DigestDeliveries.AddRange
        (
            digest.Addresses.Select
            (
                address => new DigestDelivery
                {
                    Id = Guid.NewGuid(),
                    MatrixRunId = part.Id,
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
