using Microsoft.EntityFrameworkCore;

namespace Wolfgang.Barefoot.Data;

/// <summary>
/// How a store saves (ADR 0001 §1; Barefoot#64). On a context whose provider retries on failure the
/// save runs inside the execution strategy and in a transaction it opens there, because the audit
/// trail writes its rows in the transaction of the change and refuses to open one outside the
/// strategy. On a context that does not retry it is a plain save.
/// </summary>
internal static class StoreSave
{
    /// <summary>
    /// Saves the tracked changes of a store.
    /// </summary>
    /// <param name="context">The session of the store.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The number of rows written.</returns>
    internal static Task<int> SaveAsync(this BarefootDbContext context, CancellationToken cancellationToken)
    {
        var strategy = context.Database.CreateExecutionStrategy();

        if (!strategy.RetriesOnFailure)
        {
            return context.SaveChangesAsync(cancellationToken);
        }

        var written = new Written();

        return strategy.ExecuteAsync(attempt => SaveInTransactionAsync(context, written, attempt), cancellationToken);
    }



    /// <summary>
    /// One attempt: the changes and their audit rows are written and committed together.
    /// </summary>
    /// <remarks>
    /// The audit trail has the session accept its changes when they are written, before the commit.
    /// An attempt that fails while writing the changes is tried again and writes them. One that fails
    /// after the session let go of them has nothing left to write: at the commit, or in the audit
    /// pass, which clears the session when it fails (Barefoot#900). A second attempt would report a
    /// save that stored nothing; it is refused instead, and the caller hears that the save failed.
    /// </remarks>
    /// <exception cref="DbUpdateException">The changes were written and their audit rows or their commit failed.</exception>
    private static async Task<int> SaveInTransactionAsync
    (
        BarefootDbContext context,
        Written written,
        CancellationToken cancellationToken
    )
    {
        if (written.IsSet)
        {
            throw new DbUpdateException("The changes were written, but the transaction could not be committed. They were not stored and cannot be written again by this session.");
        }

        var transaction = await context
            .Database
            .BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        await using (transaction.ConfigureAwait(false))
        {
            int rows;

            try
            {
                rows = await context
                    .SaveChangesAsync(cancellationToken)
                    .ConfigureAwait(false);
            }
            catch
            {
                // The session still holds its changes when writing them failed; it holds none when
                // the audit pass failed after they were accepted, and the transaction is rolled back.
                written.IsSet = !context.ChangeTracker.HasChanges();

                throw;
            }

            written.IsSet = true;

            await transaction
                .CommitAsync(cancellationToken)
                .ConfigureAwait(false);

            return rows;
        }
    }



    /// <summary>
    /// Whether an attempt of one save got as far as writing the changes.
    /// </summary>
    private sealed class Written
    {
        public bool IsSet { get; set; }
    }
}
