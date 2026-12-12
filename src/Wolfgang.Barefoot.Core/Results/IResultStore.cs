using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Core.Results;

/// <summary>
/// The runs of the stored searches, read for the Results screen (DESIGN §12, Results). Every read
/// says whose searches it may see; a search it may not see is answered as one that does not exist.
/// What a run found is read through <see cref="Digests.IDigestSource"/>.
/// </summary>
public interface IResultStore
{
    /// <summary>
    /// Every run of a search, in no particular order: the entries of the run picker.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The runs, each with the instant its run started and how it went for the search; empty for
    /// a search that never ran; <see langword="null"/> when there is no such search or it is not seen.
    /// </returns>
    Task<IReadOnlyList<ResultRunResponse>?> ReadRunsAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// The run and the search one search's part of a run belongs to.
    /// </summary>
    /// <param name="searchRunId">The id of the search's part of the run.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="null"/> when there is no such part, or its search is not seen.
    /// </returns>
    Task<SearchRunKey?> FindSearchRunAsync
    (
        Guid searchRunId,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Every round trip of a flight set, in no particular order, each with its flights each way.
    /// A flight set is seen when a search that wanted it is seen.
    /// </summary>
    /// <param name="flightSetId">The flight set.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The round trips; empty for a set that found none; <see langword="null"/> when there is no
    /// such set, or no search that wanted it is seen.
    /// </returns>
    Task<IReadOnlyList<StoredFlightOption>?> ReadFlightOptionsAsync
    (
        Guid flightSetId,
        Visibility visibility,
        CancellationToken cancellationToken
    );
}
