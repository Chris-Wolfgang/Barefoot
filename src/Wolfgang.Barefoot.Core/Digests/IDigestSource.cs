namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// What a run found for a search, read for building the search's digest (DESIGN §9).
/// </summary>
public interface IDigestSource
{
    /// <summary>
    /// Every room the run found for the search: one entry per room of each lookup the search
    /// wanted, in the order of check-in date, then room name. Empty when the search is not part of
    /// the run or nothing was found.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<FoundRoom>> ReadRoomsAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );
}
