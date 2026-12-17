using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Stored searches held in memory, for tests of the service that keeps them. Like the real store, a
/// name is unique per owner once trimmed and with case ignored, a change names the version it was
/// read at and moves it on, only what the store holds can be named, a search without flights keeps
/// no flight value, and only a Draft that never ran can be deleted. It lists by name and pages by
/// cursor.
/// </summary>
/// <remarks>
/// The resorts, airports, room values and recipients a search may name are the ones put in with
/// the <c>Hold</c> methods. Text is found in a search's name and in the code or name of a resort or
/// airport it names.
/// </remarks>
public sealed class InMemorySearchStore : ISearchStore
{
    private readonly Dictionary<Guid, Held> _searches = [];

    private readonly Dictionary<Guid, Choice> _resorts = [];

    private readonly Dictionary<Guid, Choice> _airports = [];

    private readonly Dictionary<Guid, Choice> _roomValues = [];

    private readonly Dictionary<Guid, Choice> _recipients = [];

    private readonly HashSet<Guid> _ran = [];



    /// <summary>
    /// Adds a resort a search may name.
    /// </summary>
    /// <param name="id">The resort's id.</param>
    /// <param name="code">The resort's code; a search gives its resorts in the order of their codes.</param>
    /// <param name="name">The resort's name.</param>
    public void HoldResort(Guid id, string code, string name)
    {
        _resorts[id] = new Choice(code, name);
    }



    /// <summary>
    /// Adds a departure airport a search may name.
    /// </summary>
    /// <param name="id">The airport's id.</param>
    /// <param name="code">The airport's code; a search gives its airports in the order of their codes.</param>
    /// <param name="name">The airport's name.</param>
    public void HoldAirport(Guid id, string code, string name)
    {
        _airports[id] = new Choice(code, name);
    }



    /// <summary>
    /// Adds a room value a search may filter by, in the list of its kind.
    /// </summary>
    /// <param name="id">The value's id.</param>
    /// <param name="kind">The vocabulary it belongs to.</param>
    /// <param name="value">The value; a search gives its values in the order of this text.</param>
    public void HoldRoomValue(Guid id, VocabularyKind kind, string value)
    {
        _roomValues[id] = new Choice(value, value, kind);
    }



    /// <summary>
    /// Adds a recipient to an owner's address book; only that owner's searches may name it.
    /// </summary>
    /// <param name="id">The recipient's id.</param>
    /// <param name="ownerId">The owner of the address book.</param>
    /// <param name="address">The address; a search gives its recipients in the order of their addresses.</param>
    public void HoldRecipient(Guid id, Guid ownerId, string address)
    {
        _recipients[id] = new Choice(address, address, OwnerId: ownerId);
    }



    /// <summary>
    /// Records that a run took a search, so that it can no longer be deleted.
    /// </summary>
    /// <param name="searchId">The search.</param>
    public void MarkRan(Guid searchId)
    {
        _ran.Add(searchId);
    }



    /// <inheritdoc />
    public Task<SearchResponse?> FindAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Seen(searchId, visibility)?.Response);
    }



    /// <inheritdoc />
    public Task<Page<SearchResponse>> ListAsync
    (
        Visibility visibility,
        SearchFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = _searches
            .Values
            .Where
            (
                held => visibility.Sees(held.OwnerId)
                    && (filter.Status is not { } status || held.Status == status)
                    && (filter.OwnerId is not { } owner || held.OwnerId == owner)
                    && Finds(filter.Find, held.Definition)
            )
            .Select(held => held.Response)
            .ToList();

        return Task.FromResult(PageOf(matching, query));
    }



    /// <inheritdoc />
    public Task<SearchWrite> AddAsync(NewSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);
        cancellationToken.ThrowIfCancellationRequested();

        if (RefusalOf(search.OwnerId, searchId: null, search.Definition) is { } refusal)
        {
            return Task.FromResult(refusal);
        }

        var added = new Held(Guid.NewGuid(), search.OwnerId, SearchStatus.Draft, Version: 1, Stored(search.Definition));
        _searches[added.Id] = added;

        return Task.FromResult(SearchWrite.Stored(added.Response));
    }



    /// <inheritdoc />
    public Task<SearchWrite> UpdateAsync
    (
        Guid searchId,
        long version,
        SearchDefinition definition,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(definition);
        cancellationToken.ThrowIfCancellationRequested();

        var held = Seen(searchId, visibility);

        if (held is null || held.Version != version)
        {
            return Task.FromResult(new SearchWrite(held is null ? SearchWriteOutcome.NotFound : SearchWriteOutcome.Stale));
        }

        if (RefusalOf(held.OwnerId, searchId, definition) is { } refusal)
        {
            return Task.FromResult(refusal);
        }

        var changed = held with { Version = held.Version + 1, Definition = Stored(definition) };
        _searches[searchId] = changed;

        return Task.FromResult(SearchWrite.Stored(changed.Response));
    }



    /// <inheritdoc />
    public Task<int> CountActiveAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_searches.Values.Count(held => held.OwnerId == ownerId && held.Status == SearchStatus.Active));
    }



    /// <inheritdoc />
    public Task<SearchWrite> SetStatusAsync
    (
        Guid searchId,
        long version,
        SearchStatus status,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var held = Seen(searchId, visibility);

        if (held is null || held.Version != version)
        {
            return Task.FromResult(new SearchWrite(held is null ? SearchWriteOutcome.NotFound : SearchWriteOutcome.Stale));
        }

        // Like the real store, a status that does not change writes nothing and keeps the version.
        var changed = held.Status == status
            ? held
            : held with { Status = status, Version = held.Version + 1 };
        _searches[searchId] = changed;

        return Task.FromResult(SearchWrite.Stored(changed.Response));
    }



    /// <inheritdoc />
    public Task<SearchWriteOutcome> DeleteAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var held = Seen(searchId, visibility);

        if (held is null || held.Version != version)
        {
            return Task.FromResult(held is null ? SearchWriteOutcome.NotFound : SearchWriteOutcome.Stale);
        }

        if (held.Status != SearchStatus.Draft || _ran.Contains(searchId))
        {
            return Task.FromResult(SearchWriteOutcome.StatusConflict);
        }

        _searches.Remove(searchId);

        return Task.FromResult(SearchWriteOutcome.Stored);
    }



    private Held? Seen(Guid searchId, Visibility visibility)
    {
        return _searches.TryGetValue(searchId, out var held) && visibility.Sees(held.OwnerId)
            ? held
            : null;
    }



    /// <summary>
    /// Why a definition cannot be stored for an owner, or <see langword="null"/> when it can: the
    /// first thing it names that the owner's search cannot name, else a name the owner has already.
    /// </summary>
    private SearchWrite? RefusalOf(Guid ownerId, Guid? searchId, SearchDefinition definition)
    {
        var stored = FlightFields.DropUnused(definition);
        var choices = stored.ResortIds.Select(id => (Field: nameof(SearchDefinition.ResortIds), Id: id, IsKnown: _resorts.ContainsKey(id)))
            .Concat(stored.DepartureAirportIds.Select(id => (Field: nameof(SearchDefinition.DepartureAirportIds), Id: id, IsKnown: _airports.ContainsKey(id))))
            .Concat(Values(stored.RoomLevelIds, nameof(SearchDefinition.RoomLevelIds), VocabularyKind.RoomLevel))
            .Concat(Values(stored.RoomViewIds, nameof(SearchDefinition.RoomViewIds), VocabularyKind.RoomView))
            .Concat(Values(stored.RoomTypeIds, nameof(SearchDefinition.RoomTypeIds), VocabularyKind.RoomType))
            .Concat(Values(stored.MustHaveFeatureIds, nameof(SearchDefinition.MustHaveFeatureIds), VocabularyKind.RoomFeature))
            .Concat(stored.RecipientIds.Select(id => (Field: nameof(SearchDefinition.RecipientIds), Id: id, IsKnown: _recipients.TryGetValue(id, out var recipient) && recipient.OwnerId == ownerId)));

        var unknown = choices.FirstOrDefault(choice => !choice.IsKnown);

        if (unknown.Field is not null)
        {
            return SearchWrite.ChoiceUnknown(unknown.Field, unknown.Id);
        }

        var normalized = SearchMatrix.NormalizeName(stored.Name);
        var taken = _searches.Values.Any
        (
            held => held.OwnerId == ownerId
                && held.Id != searchId
                && string.Equals(SearchMatrix.NormalizeName(held.Definition.Name), normalized, StringComparison.Ordinal)
        );

        return taken
            ? new SearchWrite(SearchWriteOutcome.NameTaken)
            : null;
    }



    private IEnumerable<(string Field, Guid Id, bool IsKnown)> Values(IReadOnlyList<Guid> ids, string field, VocabularyKind kind)
    {
        return ids.Select(id => (field, id, _roomValues.TryGetValue(id, out var value) && value.Kind == kind));
    }



    /// <summary>
    /// A definition as the real store gives it back: without flight values when flights are off,
    /// and with each row named once, in the order of its code, value or address.
    /// </summary>
    private SearchDefinition Stored(SearchDefinition definition)
    {
        var stored = FlightFields.DropUnused(definition);

        return stored with
        {
            ResortIds = Ordered(stored.ResortIds, _resorts),
            DepartureAirportIds = Ordered(stored.DepartureAirportIds, _airports),
            RoomLevelIds = Ordered(stored.RoomLevelIds, _roomValues),
            RoomViewIds = Ordered(stored.RoomViewIds, _roomValues),
            RoomTypeIds = Ordered(stored.RoomTypeIds, _roomValues),
            MustHaveFeatureIds = Ordered(stored.MustHaveFeatureIds, _roomValues),
            RecipientIds = Ordered(stored.RecipientIds, _recipients),
        };
    }



    private static List<Guid> Ordered(IReadOnlyList<Guid> ids, Dictionary<Guid, Choice> choices)
    {
        return ids
            .Distinct()
            .OrderBy(id => choices[id].Code, StringComparer.Ordinal)
            .ToList();
    }



    /// <summary>
    /// Whether the text is in the search's name or in the code or name of a resort or departure
    /// airport it names, whatever its case; every search matches no text.
    /// </summary>
    private bool Finds(string? find, SearchDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(find))
        {
            return true;
        }

        var text = find.Trim();

        // Stryker disable once Linq : Any over side-effect-free Contains calls gives the same answer whatever the order; every named resort is held, so no lookup can throw.
        return definition.ResortIds.Select(id => _resorts[id])
            .Concat(definition.DepartureAirportIds.Select(id => _airports[id]))
            .SelectMany(choice => new[] { choice.Code, choice.Name })
            .Append(definition.Name)
            .Any(candidate => candidate.Contains(text, StringComparison.OrdinalIgnoreCase));
    }



    /// <summary>
    /// One page of searches ordered by name and then id, fetched the way a store fetches them: from
    /// the cursor onwards in the direction it points, one row more than the page holds.
    /// </summary>
    private static Page<SearchResponse> PageOf(List<SearchResponse> searches, PageQuery query)
    {
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var keyed = searches.Select(search => (Search: search, Name: SearchMatrix.NormalizeName(search.Definition.Name)));

        if (cursor is not null)
        {
            var sign = ascending ? 1 : -1;

            keyed = keyed.Where
            (
                row => Math.Sign(string.CompareOrdinal(row.Name, cursor.SortValue)) == sign
                    || (string.Equals(row.Name, cursor.SortValue, StringComparison.Ordinal) && Math.Sign(row.Search.Id.CompareTo(cursor.RowId)) == sign)
            );
        }

        var ordered = ascending
            ? keyed
                .OrderBy(row => row.Name, StringComparer.Ordinal)
                .ThenBy(row => row.Search.Id)
            : keyed
                .OrderByDescending(row => row.Name, StringComparer.Ordinal)
                .ThenByDescending(row => row.Search.Id);

        return PageSlice.Of
        (
            query,
            ordered
                .Take(query.Size + 1)
                .Select(row => row.Search)
                .ToList(),
            searches.Count,
            search => (SearchMatrix.NormalizeName(search.Definition.Name), search.Id)
        );
    }



    /// <summary>A row a search may name: what it is ordered by, what text finds it, and whose or which kind it is.</summary>
    private sealed record Choice(string Code, string Name, VocabularyKind? Kind = null, Guid? OwnerId = null);



    /// <summary>A search as the store holds it.</summary>
    private sealed record Held(Guid Id, Guid OwnerId, SearchStatus Status, long Version, SearchDefinition Definition)
    {
        public SearchResponse Response => new(Id, OwnerId, Status, Version, Definition);
    }
}
