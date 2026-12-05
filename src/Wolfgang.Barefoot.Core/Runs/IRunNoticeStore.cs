namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// What starting a run needs beyond the run itself (DESIGN §4): the names to tell owners what was
/// left out, and taking a search out of the runs once its one-time window has passed.
/// </summary>
public interface IRunNoticeStore
{
    /// <summary>
    /// Whose each of the searches is and what each of the resorts is called. An id that names
    /// nothing is left out.
    /// </summary>
    /// <param name="searchIds">The searches.</param>
    /// <param name="resortIds">The resorts.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunNoticeFacts> ReadFactsAsync
    (
        IReadOnlyCollection<Guid> searchIds,
        IReadOnlyCollection<Guid> resortIds,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// The resorts that are online and that an issue still open says were skipped for being
    /// offline, whether or not a search that runs includes them.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<Guid>> ReadResortsBackOnlineAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Makes each of the searches that is active inactive: it no longer runs, and its results are
    /// kept. A search that is not active stays as it is.
    /// </summary>
    /// <param name="searchIds">The searches.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>How many searches were made inactive.</returns>
    Task<int> DeactivateAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken);
}
