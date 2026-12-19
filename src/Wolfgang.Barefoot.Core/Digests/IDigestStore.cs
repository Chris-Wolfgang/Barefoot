using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// Where the digests a run builds are kept until they are sent (ADR 0006 §1).
/// </summary>
public interface IDigestStore
{
    /// <summary>
    /// How far a search has come within a run, or <see langword="null"/> when the search is not
    /// part of the run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<SearchRunStage?> ReadStageAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Stores a search's digest for a run, one delivery per address, each waiting to be sent, and
    /// moves the search to <see cref="SearchRunStage.Aggregated"/>, all in one step. A search that
    /// is already there keeps the digest it has: nothing is stored a second time (ADR 0012 §4).
    /// </summary>
    /// <param name="digest">The message and who it goes to.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether the digest was stored; <see langword="false"/> when the search already had one.</returns>
    Task<bool> StoreAsync(DigestToStore digest, CancellationToken cancellationToken);



    /// <summary>
    /// Stores the totals of a search's part of a run in place of any it had (Barefoot#828).
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="totals">The totals.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether they were stored; <see langword="false"/> when the search is not part of the run.</returns>
    Task<bool> StoreTotalsAsync
    (
        Guid runId,
        Guid searchId,
        PartTotals totals,
        CancellationToken cancellationToken
    );
}
