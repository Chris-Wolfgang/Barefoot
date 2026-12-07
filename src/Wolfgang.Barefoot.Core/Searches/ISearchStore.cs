using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// The stored searches (DESIGN §4; ADR 0004). Every read says whose searches it may see; a search
/// it may not see is answered as one that does not exist.
/// </summary>
/// <remarks>
/// A search that does not include flights is given without a cabin, departure airports, a longest
/// flight or a most stops, whatever its row holds.
/// </remarks>
public interface ISearchStore
{
    /// <summary>
    /// One search, or <see langword="null"/> when there is none with the id or it is not seen.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<SearchResponse?> FindAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// One page of the searches that are seen and match the filter.
    /// </summary>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="filter">What to narrow the list to.</param>
    /// <param name="query">Which page, ordered by one of <see cref="SearchLists.Fields"/>.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<SearchResponse>> ListAsync
    (
        Visibility visibility,
        SearchFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    );
}
