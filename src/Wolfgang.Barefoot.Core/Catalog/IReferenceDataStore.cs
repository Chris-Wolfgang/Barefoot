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
    /// Text an airport's code, name or city must contain, whatever its case, or
    /// <see langword="null"/> to list them all.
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



    /// <summary>
    /// Stores a resort's short name and drive time, at the version the change was made at. The
    /// site's own facts are not touched.
    /// </summary>
    /// <param name="id">The resort's id.</param>
    /// <param name="version">The version the resort was read at.</param>
    /// <param name="edit">The two values, as they are stored.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// What became of the change and, when it was stored, the resort as an Admin reads it: with the
    /// number of searches that include it.
    /// </returns>
    Task<ReferenceWrite<ResortResponse>> ChangeResortAsync
    (
        Guid id,
        long version,
        ResortEdit edit,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Stores an airport's time zone, at the version the change was made at. The site's own facts
    /// are not touched.
    /// </summary>
    /// <param name="id">The airport's id.</param>
    /// <param name="version">The version the airport was read at.</param>
    /// <param name="timeZoneId">The IANA id of the zone, as it is stored.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// What became of the change and, when it was stored, the airport as an Admin reads it: with the
    /// number of searches that depart from it.
    /// </returns>
    Task<ReferenceWrite<AirportResponse>> ChangeAirportZoneAsync
    (
        Guid id,
        long version,
        string timeZoneId,
        CancellationToken cancellationToken
    );
}
