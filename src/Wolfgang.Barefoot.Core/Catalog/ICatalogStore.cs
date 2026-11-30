using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The catalog of airports and resorts as a refresh needs it (DESIGN §5): everything it holds at
/// once, and one write that applies the changes of a snapshot and records the snapshot.
/// </summary>
/// <remarks>
/// The store decides nothing. What a snapshot changes is worked out by the caller; the store writes
/// it, together with one row that says what came of the snapshot (ADR 0017 §5), or neither.
/// </remarks>
public interface ICatalogStore
{
    /// <summary>
    /// Every airport the catalog holds, one per code. An active one can be flown from.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<CatalogEntry<AirportSnapshotEntry>>> ReadAirportsAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Every resort the catalog holds, one per code. An active one is online.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<CatalogEntry<ResortSnapshotEntry>>> ReadResortsAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Applies the changes of a snapshot of airports and records the snapshot, in one transaction.
    /// </summary>
    /// <param name="changes">What changes, and what is recorded.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task ApplyAsync(CatalogChanges<AirportSnapshotEntry> changes, CancellationToken cancellationToken);



    /// <summary>
    /// Applies the changes of a snapshot of resorts and records the snapshot, in one transaction.
    /// </summary>
    /// <param name="changes">What changes, and what is recorded.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task ApplyAsync(CatalogChanges<ResortSnapshotEntry> changes, CancellationToken cancellationToken);
}
