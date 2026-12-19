using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// Reads the reference data (DESIGN §7): when it was last refreshed, and the airports and the
/// resorts a page at a time, for the search editor's pickers and the Admin's Reference data page.
/// </summary>
public sealed class ReferenceData
{
    private readonly IReferenceDataStore _store;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The reference data.</param>
    public ReferenceData(IReferenceDataStore store)
    {
        ArgumentNullException.ThrowIfNull(store);

        _store = store;
    }



    /// <summary>
    /// When the reference data was last refreshed from the booking site.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<CatalogStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        var lastRefresh = await _store.ReadLastRefreshAsync(cancellationToken).ConfigureAwait(false);

        return new CatalogStatusResponse(lastRefresh);
    }



    /// <summary>
    /// One page of the airports.
    /// </summary>
    /// <param name="find">
    /// Text an airport's code, name or city must contain, or <see langword="null"/> to list them all.
    /// </param>
    /// <param name="page">Which page.</param>
    /// <param name="forAdmin">Whether the caller is an Admin, who is told how many searches use each airport.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public Task<Page<AirportResponse>> ListAirportsAsync
    (
        string? find,
        PageRequest page,
        bool forAdmin,
        CancellationToken cancellationToken
    )
    {
        return _store.ListAirportsAsync(find, QueryOf(page, ReferenceLists.AirportFields, find), forAdmin, cancellationToken);
    }



    /// <summary>
    /// One page of the resorts, offline ones included.
    /// </summary>
    /// <param name="find">
    /// Text a resort's code, name, short name or island must contain, or <see langword="null"/> to
    /// list them all.
    /// </param>
    /// <param name="page">Which page.</param>
    /// <param name="forAdmin">Whether the caller is an Admin, who is told how many searches include each resort.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public Task<Page<ResortResponse>> ListResortsAsync
    (
        string? find,
        PageRequest page,
        bool forAdmin,
        CancellationToken cancellationToken
    )
    {
        return _store.ListResortsAsync(find, QueryOf(page, ReferenceLists.ResortFields, find), forAdmin, cancellationToken);
    }



    /// <summary>
    /// Sets a resort's short name and drive time, at the version it was read at (DESIGN §7). The
    /// site's own facts are read-only. Only an Admin may call it; the endpoint checks that.
    /// </summary>
    /// <param name="id">The resort's id.</param>
    /// <param name="version">The version the resort was read at.</param>
    /// <param name="request">The two values as entered.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The resort as stored, with its new version.</returns>
    /// <exception cref="ErrorCodeException">
    /// What <see cref="ResortEntry.Of"/> refuses; <see cref="ReferenceErrors.ResortNotFound"/>: there
    /// is no such resort; <see cref="PreconditionErrors.Failed"/>: the resort has changed since
    /// <paramref name="version"/>.
    /// </exception>
    public async Task<ResortResponse> UpdateResortAsync
    (
        Guid id,
        long version,
        UpdateResortRequest request,
        CancellationToken cancellationToken
    )
    {
        var edit = ResortEntry.Of(request);

        var write = await _store
            .ChangeResortAsync(id, version, edit, cancellationToken)
            .ConfigureAwait(false);

        return write.Outcome switch
        {
            ReferenceWriteOutcome.Done => write.Value!,
            ReferenceWriteOutcome.NotFound => throw new ErrorCodeException(ReferenceErrors.ResortNotFound, id),
            _ => throw new ErrorCodeException(PreconditionErrors.Failed),
        };
    }



    /// <summary>
    /// The page asked for, read and checked against the fields the list can be ordered by and
    /// against the text found: a cursor from the list narrowed by other text is refused, since the
    /// position and total it carries are not this list's. Whether the caller is an Admin changes
    /// what each row shows, not which rows there are, so it is not part of the filter.
    /// </summary>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    private static PageQuery QueryOf(PageRequest page, IReadOnlyList<string> fields, string? find)
    {
        ArgumentNullException.ThrowIfNull(page);

        return PageQuery.TryResolve(page, fields, ReferenceLists.ByCode, PageFilter.Of(find), out var query)
            ? query
            : throw new ErrorCodeException(PageErrors.Malformed);
    }
}
