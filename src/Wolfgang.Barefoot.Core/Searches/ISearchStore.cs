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
    /// One page of the searches that are seen and match the filter. Each stored search is given with
    /// <see cref="SearchResponse.Resorts"/> and <see cref="SearchResponse.DepartureAirportCodes"/>,
    /// which no other call fills.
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



    /// <summary>
    /// How many of an owner's searches are Active.
    /// </summary>
    /// <param name="ownerId">The owner.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<int> CountActiveAsync(Guid ownerId, CancellationToken cancellationToken);



    /// <summary>
    /// Puts a search that is still at the version the caller read into a status. Which moves are
    /// allowed is not decided here.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="status">The status it is to have.</param>
    /// <param name="visibility">Whose searches may be changed.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see cref="SearchWriteOutcome.Stored"/> with the search as stored, or
    /// <see cref="SearchWriteOutcome.NotFound"/> or <see cref="SearchWriteOutcome.Stale"/>.
    /// </returns>
    Task<SearchWrite> SetStatusAsync
    (
        Guid searchId,
        long version,
        SearchStatus status,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Deletes a Draft that never ran and is still at the version the caller read, with the rows it
    /// names.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="visibility">Whose searches may be deleted.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see cref="SearchWriteOutcome.Stored"/> once it is deleted, or
    /// <see cref="SearchWriteOutcome.NotFound"/>, <see cref="SearchWriteOutcome.Stale"/>, or
    /// <see cref="SearchWriteOutcome.StatusConflict"/> for a search that is not a Draft or has run.
    /// </returns>
    Task<SearchWriteOutcome> DeleteAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    );
}
