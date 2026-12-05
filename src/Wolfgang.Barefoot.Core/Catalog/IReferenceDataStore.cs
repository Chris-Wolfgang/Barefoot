using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// The reference data as the pickers and the Admin's Reference data page read it (DESIGN §7).
/// </summary>
public interface IReferenceDataStore
{
    /// <summary>
    /// One page of the airports.
    /// </summary>
    /// <param name="find">
    /// Text an airport's code or name must contain, whatever its case, or <see langword="null"/> to
    /// list them all.
    /// </param>
    /// <param name="query">Which page, ordered by one of <see cref="ReferenceLists.AirportFields"/>.</param>
    /// <param name="withSearchCounts">
    /// Whether each airport says how many searches depart from it. Only an Admin is told.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<AirportResponse>> ListAirportsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// One page of the resorts, offline ones included.
    /// </summary>
    /// <param name="find">
    /// Text a resort's code, name, short name or island must contain, whatever its case, or
    /// <see langword="null"/> to list them all.
    /// </param>
    /// <param name="query">Which page, ordered by one of <see cref="ReferenceLists.ResortFields"/>.</param>
    /// <param name="withSearchCounts">
    /// Whether each resort says how many searches include it. Only an Admin is told.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<ResortResponse>> ListResortsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// When the reference data was last refreshed from the booking site: the latest snapshot that
    /// was applied. A snapshot that was refused does not count. <see langword="null"/> when none
    /// was ever applied.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<DateTimeOffset?> ReadLastRefreshAsync(CancellationToken cancellationToken);
}
