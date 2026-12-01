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



    /// <summary>
    /// Every round trip the run found for the stays the search wanted, one entry per round trip
    /// and stay, in the order of departure airport, then airfare. Empty when the search has no
    /// flights, is not part of the run, or nothing was found.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<FoundFare>> ReadFaresAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// The search as the run took it: who its digest is for, what was looked up, its digest
    /// filters and its resorts. <see langword="null"/> when the search is not part of the run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<DigestSearch?> ReadSearchAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// The run a digest compares its prices with: the latest run started before this one in which
    /// the search got a digest. <see langword="null"/> when there is none, or the run is not known.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Guid?> ReadPreviousRunAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );


    /// <summary>
    /// How much of what the search wanted from the run is done: its room lookups, and its flight
    /// lookups when it has flights. All zero when the search is not part of the run.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<DigestProgress> ReadProgressAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    );
}
