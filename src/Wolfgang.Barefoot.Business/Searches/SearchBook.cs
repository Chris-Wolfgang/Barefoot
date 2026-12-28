using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// A person's searches (DESIGN §4; Barefoot#65, #67, #68, #73): it reads them, lists them one page
/// at a time, creates one as a Draft and replaces a definition. Every call says whose searches the
/// caller sees; a search they may not see is answered as one that does not exist.
/// </summary>
public sealed class SearchBook
{
    private readonly ISearchStore _store;

    private readonly IUserStore _users;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">The stored searches.</param>
    /// <param name="users">The people who have signed in.</param>
    /// <param name="clock">The clock.</param>
    public SearchBook
    (
        ISearchStore store,
        IUserStore users,
        TimeProvider clock
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(users);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _users = users;
        _clock = clock;
    }



    /// <summary>
    /// One search.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="SearchStateErrors.NotFound"/>: there is no such search, or it is not seen.</exception>
    public async Task<SearchResponse> GetAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        return await _store.FindAsync(searchId, visibility, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(SearchStateErrors.NotFound, searchId);
    }



    /// <summary>
    /// One page of the searches the caller sees, narrowed by the filter, in name order unless the
    /// page asks for the other way round.
    /// </summary>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="filter">What to narrow the list to.</param>
    /// <param name="page">Which page.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    public Task<Page<SearchResponse>> ListAsync
    (
        Visibility visibility,
        SearchFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);

        var query = PageQuery.TryResolve(page, SearchLists.Fields, SearchLists.ByName, FilterOf(filter), out var resolved)
            ? resolved
            : throw new ErrorCodeException(PageErrors.Malformed);

        return _store.ListAsync(visibility, filter, query, cancellationToken);
    }



    /// <summary>
    /// Creates a search as a Draft. When the party was not entered (no adults), it is the owner's
    /// default from their profile: the adults, and for a Beaches search the children and infants too.
    /// </summary>
    /// <param name="ownerId">The user the search is for: the caller, or anyone for an Admin.</param>
    /// <param name="definition">What the search looks for; a Draft may leave things out (<see cref="SearchEntry"/>).</param>
    /// <param name="visibility">Whose searches the caller sees: the owner must be one of them.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="UserErrors.NotFound"/>: the owner has never signed in, or is not seen;
    /// <see cref="SearchStateErrors.OwnerCannotOwn"/>: the owner has not accepted the terms now in force;
    /// a rule the definition breaks (<see cref="SearchEntry.Of"/>);
    /// <see cref="SearchStateErrors.ChoiceUnknown"/> or <see cref="SearchStateErrors.NameTaken"/>.
    /// </exception>
    public async Task<SearchResponse> CreateAsync
    (
        Guid ownerId,
        SearchDefinition definition,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(definition);

        var owner = visibility.Sees(ownerId)
            ? await _users.FindAsync(ownerId, cancellationToken).ConfigureAwait(false)
            : null;

        if (owner is null)
        {
            throw new ErrorCodeException(UserErrors.NotFound, ownerId);
        }

        if (owner.DisclaimerVersionAccepted != Terms.CurrentVersion)
        {
            throw new ErrorCodeException(SearchStateErrors.OwnerCannotOwn, ownerId);
        }

        var entry = SearchEntry.Of(WithParty(definition, owner), SearchStatus.Draft, Today());
        var written = await _store
            .AddAsync(new NewSearch(ownerId, entry, _clock.GetUtcNow()), cancellationToken)
            .ConfigureAwait(false);

        return Accepted(written, Guid.Empty, entry);
    }



    /// <summary>
    /// Replaces a search's definition. A Draft may leave things out; a search that is or was Active
    /// must stay complete. The status does not change.
    /// </summary>
    /// <param name="searchId">The search.</param>
    /// <param name="version">The version the search was read at.</param>
    /// <param name="definition">The new definition.</param>
    /// <param name="visibility">Whose searches the caller sees.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="SearchStateErrors.NotFound"/>; <see cref="PreconditionErrors.Failed"/>: the search changed
    /// since it was read; a rule the definition breaks (<see cref="SearchEntry.Of"/>);
    /// <see cref="SearchStateErrors.ChoiceUnknown"/> or <see cref="SearchStateErrors.NameTaken"/>.
    /// </exception>
    public async Task<SearchResponse> UpdateAsync
    (
        Guid searchId,
        long version,
        SearchDefinition definition,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(definition);

        var current = await GetAsync(searchId, visibility, cancellationToken).ConfigureAwait(false);

        if (current.Version != version)
        {
            throw new ErrorCodeException(PreconditionErrors.Failed);
        }

        var entry = SearchEntry.Of(definition, current.Status, Today());
        var written = await _store
            .UpdateAsync(searchId, version, entry, visibility, cancellationToken)
            .ConfigureAwait(false);

        return Accepted(written, searchId, entry);
    }



    /// <summary>
    /// The search a write stored, or the refusal of a write that stored nothing.
    /// </summary>
    /// <param name="written">What the store answered.</param>
    /// <param name="searchId">The search written, for a refusal that names it.</param>
    /// <param name="entry">The definition written, for a refusal that names its name.</param>
    /// <exception cref="ErrorCodeException">The refusal.</exception>
    /// <exception cref="InvalidOperationException">The store answered with an outcome a write of a definition never gives.</exception>
    internal static SearchResponse Accepted(SearchWrite written, Guid searchId, SearchDefinition entry)
    {
        return written.Outcome switch
        {
            SearchWriteOutcome.Stored => written.Search!,
            SearchWriteOutcome.NotFound => throw new ErrorCodeException(SearchStateErrors.NotFound, searchId),
            SearchWriteOutcome.Stale => throw new ErrorCodeException(PreconditionErrors.Failed),
            SearchWriteOutcome.NameTaken => throw new ErrorCodeException(SearchStateErrors.NameTaken, entry.Name),
            SearchWriteOutcome.ChoiceUnknown => throw new ErrorCodeException(SearchStateErrors.ChoiceUnknown, written.Field, written.ChoiceId),
            _ => throw new InvalidOperationException($"The store answered a write with {written.Outcome}, which a write of a definition does not give."),
        };
    }



    /// <summary>
    /// The definition with the owner's default party when none was entered: the adults, and for a
    /// Beaches search the children and infants too.
    /// </summary>
    private static SearchDefinition WithParty(SearchDefinition definition, StoredUser owner)
    {
        if (definition.AdultCount != 0)
        {
            return definition;
        }

        var young = definition.Brand == Brand.Beaches && definition.ChildCount == 0 && definition.InfantCount == 0;

        return definition with
        {
            AdultCount = owner.DefaultAdultCount,
            ChildCount = young ? owner.DefaultChildCount : definition.ChildCount,
            InfantCount = young ? owner.DefaultInfantCount : definition.InfantCount,
        };
    }



    /// <summary>Today's date by the clock, in UTC: how far ahead a check-in may be is counted from it.</summary>
    private DateOnly Today()
    {
        return DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
    }



    /// <summary>
    /// The fingerprint of what narrows the list, which its cursors carry: a cursor from the list
    /// narrowed another way is refused, since the position and total it carries are not this list's.
    /// </summary>
    private static string FilterOf(SearchFilter filter)
    {
        return PageFilter.Of
        (
            filter.Status?.ToString(),
            filter.Find,
            filter.OwnerId?.ToString()
        );
    }
}
