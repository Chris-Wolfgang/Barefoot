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



    /// <summary>
    /// Stores a new search as a Draft. Without flights, no flight value is stored.
    /// </summary>
    /// <param name="search">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see cref="SearchWriteOutcome.Stored"/> with the search as stored;
    /// <see cref="SearchWriteOutcome.NameTaken"/> when the owner has a search whose name is the same
    /// once trimmed and with case ignored; <see cref="SearchWriteOutcome.ChoiceUnknown"/> when the
    /// definition names a resort, airport or room value that does not exist, a room value of
    /// another kind than its list, or a recipient that is not in the owner's address book.
    /// </returns>
    Task<SearchWrite> AddAsync(NewSearch search, CancellationToken cancellationToken);



    /// <summary>
    /// Replaces the definition of a search that is still at the version the caller read. Its
    /// status and owner stay as they are. Without flights, no flight value is kept.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="definition">The new definition, as it is to be stored.</param>
    /// <param name="visibility">Whose searches may be changed.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see cref="SearchWriteOutcome.Stored"/> with the search as stored, or one of
    /// <see cref="SearchWriteOutcome.NotFound"/>, <see cref="SearchWriteOutcome.Stale"/>,
    /// <see cref="SearchWriteOutcome.NameTaken"/> and <see cref="SearchWriteOutcome.ChoiceUnknown"/>
    /// as for <see cref="AddAsync"/>.
    /// </returns>
    Task<SearchWrite> UpdateAsync
    (
        Guid searchId,
        long version,
        SearchDefinition definition,
        Visibility visibility,
        CancellationToken cancellationToken
    );
}
