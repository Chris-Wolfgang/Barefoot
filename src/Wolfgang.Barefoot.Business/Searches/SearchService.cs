using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// Reads and edits searches for the caller (DESIGN §4): what the caller sees comes from who is signed
/// in and the roles they hold (<see cref="Visibility.Of"/>). The work is done by
/// <see cref="SearchBook"/> and <see cref="SearchLifecycle"/>.
/// </summary>
public sealed class SearchService : ISearchService
{
    private readonly SearchBook _book;

    private readonly SearchLifecycle _lifecycle;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="book">Reads, lists, creates and changes searches.</param>
    /// <param name="lifecycle">Activates, deactivates and deletes searches.</param>
    /// <param name="caller">Who the work is done for.</param>
    public SearchService
    (
        SearchBook book,
        SearchLifecycle lifecycle,
        ICaller caller
    )
    {
        ArgumentNullException.ThrowIfNull(book);
        ArgumentNullException.ThrowIfNull(lifecycle);
        ArgumentNullException.ThrowIfNull(caller);

        _book = book;
        _lifecycle = lifecycle;
        _caller = caller;
    }



    private Visibility Seen => Visibility.Of(_caller.PersonId, _caller.Roles);



    /// <inheritdoc />
    public Task<Page<SearchResponse>> ListAsync
    (
        SearchFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        return _book.ListAsync(Seen, filter, page, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return _book.GetAsync(id, Seen, cancellationToken);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="GeneralErrors.NotSignedIn"/>: no owner was named and nobody is signed in; otherwise
    /// what <see cref="SearchBook.CreateAsync"/> refuses.
    /// </exception>
    public Task<SearchResponse> CreateAsync
    (
        SearchDefinition definition,
        Guid? ownerId,
        CancellationToken cancellationToken
    )
    {
        var owner = ownerId
            ?? _caller.PersonId
            ?? throw new ErrorCodeException(GeneralErrors.NotSignedIn);

        return _book.CreateAsync(owner, definition, Seen, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> UpdateAsync
    (
        Guid id,
        long version,
        SearchDefinition definition,
        CancellationToken cancellationToken
    )
    {
        return _book.UpdateAsync(id, version, definition, Seen, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> ActivateAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _lifecycle.ActivateAsync(id, version, Seen, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> DeactivateAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _lifecycle.DeactivateAsync(id, version, Seen, cancellationToken);
    }



    /// <inheritdoc />
    public Task DeleteAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _lifecycle.DeleteAsync(id, version, Seen, cancellationToken);
    }
}
