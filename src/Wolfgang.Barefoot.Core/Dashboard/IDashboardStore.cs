namespace Wolfgang.Barefoot.Core.Dashboard;

/// <summary>
/// Reads what a person's Dashboard is built from (DESIGN §12). Every read but
/// <see cref="ReadLatestAsync"/> is about one person's own searches and the digests sent to them; what
/// a run found is read through <see cref="Results.IResultStore"/> and <see cref="Digests.IDigestSource"/>.
/// </summary>
public interface IDashboardStore
{
    /// <summary>
    /// The counts and instants of the status strip.
    /// </summary>
    /// <param name="personId">The person.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<DashboardStrip> ReadStripAsync(Guid personId, CancellationToken cancellationToken);



    /// <summary>
    /// The digest most recently sent to a person.
    /// </summary>
    /// <param name="personId">The person.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns><see langword="null"/> when no digest has been sent to them.</returns>
    Task<SentDigest?> ReadLatestDigestAsync(Guid personId, CancellationToken cancellationToken);



    /// <summary>
    /// A person's searches on the last runs any of them took part in, one entry for each search on
    /// each run, the latest run first and, within a run, by search name.
    /// </summary>
    /// <param name="personId">The person.</param>
    /// <param name="runCount">The most runs to read.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="runCount"/> is negative.</exception>
    Task<IReadOnlyList<SearchRunFacts>> ReadRecentAsync(Guid personId, int runCount, CancellationToken cancellationToken);



    /// <summary>
    /// The latest run each of the searches took part in, whoever owns them: what the searches list
    /// shows as a search's last run (DESIGN §4; Barefoot#73). The caller has already decided which
    /// searches may be seen.
    /// </summary>
    /// <param name="searchIds">The searches.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// One entry for each search that took part in a run, in no set order; a search that never did
    /// has none. The latest run is the one that started last; two that started at the same instant are
    /// settled by their ids, always the same way. The entries carry no digest instant.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="searchIds"/> is <see langword="null"/>.</exception>
    Task<IReadOnlyList<SearchRunFacts>> ReadLatestAsync(IReadOnlyCollection<Guid> searchIds, CancellationToken cancellationToken);
}
