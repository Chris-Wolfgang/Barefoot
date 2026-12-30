using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Paging;

namespace Wolfgang.Barefoot.Data.Searches;

/// <summary>
/// The stored searches, kept in the database (DESIGN §4; ADR 0004): each search's row and the rows
/// that name its resorts, departure airports, room filters and recipients.
/// </summary>
public sealed class SearchStore : ISearchStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public SearchStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<SearchResponse?> FindAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        // Serves: one search by its key, when it is seen.
        var search = await _context
            .SearchMatrices
            .AsNoTracking()
            .Where(visibility.Searches())
            .SingleOrDefaultAsync(stored => stored.Id == searchId, cancellationToken)
            .ConfigureAwait(false);

        if (search is null)
        {
            return null;
        }

        var responses = await ResponsesOfAsync([search], isListed: false, cancellationToken).ConfigureAwait(false);

        return responses[0];
    }



    /// <inheritdoc />
    public async Task<Page<SearchResponse>> ListAsync
    (
        Visibility visibility,
        SearchFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);

        var matching = Matching(visibility, filter);

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of searches in name order. One owner's list uses the unique index on
        // search_matrix (owner_id, normalized_name), where a name is one search. The list of every
        // owner uses the index on (normalized_name, id), where the id breaks the ties.
        var fetched = await Keyset
            .FromCursor(matching, query, search => search.NormalizedName, search => search.Id)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            await ResponsesOfAsync(fetched, isListed: true, cancellationToken).ConfigureAwait(false),
            total,
            search => (SearchMatrix.NormalizeName(search.Definition.Name), search.Id)
        );
    }



    /// <inheritdoc />
    public async Task<SearchWrite> AddAsync(NewSearch search, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(search);

        var definition = FlightFields.DropUnused(search.Definition);
        var normalizedName = SearchMatrix.NormalizeName(definition.Name);

        if (await UnknownChoiceAsync(search.OwnerId, definition, cancellationToken).ConfigureAwait(false) is { } unknown)
        {
            return unknown;
        }

        if (await IsNameTakenAsync(search.OwnerId, normalizedName, searchId: null, cancellationToken).ConfigureAwait(false))
        {
            return new SearchWrite(SearchWriteOutcome.NameTaken);
        }

        var added = new SearchMatrix
        {
            Id = Guid.NewGuid(),
            OwnerId = search.OwnerId,
            Name = definition.Name,
            NormalizedName = normalizedName,
            Brand = definition.Brand,
            Status = SearchStatus.Draft,
            NightCount = definition.NightCount,
            AdultCount = definition.AdultCount,
            WindowKind = definition.WindowKind,
            CreatedUtc = search.CreatedUtc,
            ModifiedAtUtc = search.CreatedUtc,
        };
        Apply(added, definition);
        _context.SearchMatrices.Add(added);
        LinkRows(added.Id, definition, new Links([], [], [], []));

        return await SaveAsync(added.Id, search.OwnerId, normalizedName, Visibility.OnlyOf(search.OwnerId), cancellationToken).ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<SearchWrite> UpdateAsync
    (
        Guid searchId,
        long version,
        SearchDefinition definition,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(definition);

        var stored = FlightFields.DropUnused(definition);
        var normalizedName = SearchMatrix.NormalizeName(stored.Name);

        var search = await FindToChangeAsync(searchId, visibility, cancellationToken).ConfigureAwait(false);

        if (search is null)
        {
            return new SearchWrite(SearchWriteOutcome.NotFound);
        }

        if (search.Version != version)
        {
            return Refuse(new SearchWrite(SearchWriteOutcome.Stale));
        }

        if (await UnknownChoiceAsync(search.OwnerId, stored, cancellationToken).ConfigureAwait(false) is { } unknown)
        {
            return Refuse(unknown);
        }

        if (await IsNameTakenAsync(search.OwnerId, normalizedName, searchId, cancellationToken).ConfigureAwait(false))
        {
            return Refuse(new SearchWrite(SearchWriteOutcome.NameTaken));
        }

        search.Name = stored.Name;
        search.NormalizedName = normalizedName;
        Apply(search, stored);

        // A definition is replaced as a whole, its rows included: the version moves on even when
        // only the rows it names changed, so that the ETag of the search changes with them.
        _context
            .Entry(search)
            .Property(held => held.Name)
            .IsModified = true;

        LinkRows(searchId, stored, await LinksOfAsync(searchId, cancellationToken).ConfigureAwait(false));

        return await SaveAsync(searchId, search.OwnerId, normalizedName, visibility, cancellationToken).ConfigureAwait(false);
    }



    /// <inheritdoc />
    public Task<int> CountActiveAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        // Serves: how many of one owner's searches are Active. Uses the unique index on
        // search_matrix (owner_id, normalized_name) to find the owner's searches.
        return _context
            .SearchMatrices
            .CountAsync(search => search.OwnerId == ownerId && search.Status == SearchStatus.Active, cancellationToken);
    }



    /// <inheritdoc />
    public async Task<SearchWrite> SetStatusAsync
    (
        Guid searchId,
        long version,
        SearchStatus status,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var search = await FindToChangeAsync(searchId, visibility, cancellationToken).ConfigureAwait(false);

        if (search is null)
        {
            return new SearchWrite(SearchWriteOutcome.NotFound);
        }

        if (search.Version != version)
        {
            return Refuse(new SearchWrite(SearchWriteOutcome.Stale));
        }

        search.Status = status;

        return await SaveAsync(searchId, search.OwnerId, search.NormalizedName, visibility, cancellationToken).ConfigureAwait(false);
    }



    /// <inheritdoc />
    public async Task<SearchWriteOutcome> DeleteAsync
    (
        Guid searchId,
        long version,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var search = await FindToChangeAsync(searchId, visibility, cancellationToken).ConfigureAwait(false);

        if (search is null)
        {
            return SearchWriteOutcome.NotFound;
        }

        if (search.Version != version)
        {
            return Refuse(SearchWriteOutcome.Stale);
        }

        if (search.Status != SearchStatus.Draft || await HasRunAsync(searchId, cancellationToken).ConfigureAwait(false))
        {
            return Refuse(SearchWriteOutcome.StatusConflict);
        }

        var links = await LinksOfAsync(searchId, cancellationToken).ConfigureAwait(false);
        _context.SearchResorts.RemoveRange(links.Resorts);
        _context.SearchDepartureAirports.RemoveRange(links.Airports);
        _context.SearchRoomFilters.RemoveRange(links.Filters);
        _context.SearchRecipients.RemoveRange(links.Recipients);
        _context.SearchMatrices.Remove(search);

        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed the search between this read and this delete.
            _context.ChangeTracker.Clear();

            return SearchWriteOutcome.Stale;
        }
        catch (DbUpdateException)
        {
            // A run can take the search between the check and the delete; its row then holds the
            // search, and the delete is refused like that of any search that ran. Any other failure
            // goes on.
            _context.ChangeTracker.Clear();

            if (!await HasRunAsync(searchId, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return SearchWriteOutcome.StatusConflict;
        }

        // Every row read here was deleted, and a deleted row is no longer tracked once it is saved,
        // so the context already tracks nothing.
        return SearchWriteOutcome.Stored;
    }



    /// <summary>
    /// One search by its key, tracked to be changed, or <see langword="null"/> when there is none or
    /// it is not seen.
    /// </summary>
    private Task<SearchMatrix?> FindToChangeAsync(Guid searchId, Visibility visibility, CancellationToken cancellationToken)
    {
        // Serves: one search by its key, to change, when it is seen.
        return _context
            .SearchMatrices
            .Where(visibility.Searches())
            .SingleOrDefaultAsync(held => held.Id == searchId, cancellationToken);
    }



    private Task<bool> HasRunAsync(Guid searchId, CancellationToken cancellationToken)
    {
        // Serves: whether a search ever took part in a run. Uses the index EF gives the foreign key
        // matrix_run (search_matrix_id).
        return _context
            .MatrixRuns
            .AnyAsync(part => part.SearchMatrixId == searchId, cancellationToken);
    }



    /// <summary>
    /// Forgets the search read to be changed and gives back the answer that refuses the change, so
    /// that the next write on the context reads the search again and not the copy it holds.
    /// </summary>
    private T Refuse<T>(T answer)
    {
        _context.ChangeTracker.Clear();

        return answer;
    }



    /// <summary>
    /// Saves the search put into the context and gives it back as stored.
    /// </summary>
    /// <exception cref="DbUpdateException">The save failed for a reason other than a lost race.</exception>
    private async Task<SearchWrite> SaveAsync
    (
        Guid searchId,
        Guid ownerId,
        string normalizedName,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone else changed the search between this read and this write.
            _context.ChangeTracker.Clear();

            return new SearchWrite(SearchWriteOutcome.Stale);
        }
        catch (DbUpdateException)
        {
            // Two saves of the same name can both pass the check; the unique index then refuses the
            // second, which is answered as taken, like any other. Any other failure goes on.
            _context.ChangeTracker.Clear();

            if (!await IsNameTakenAsync(ownerId, normalizedName, searchId, cancellationToken).ConfigureAwait(false))
            {
                throw;
            }

            return new SearchWrite(SearchWriteOutcome.NameTaken);
        }

        _context.ChangeTracker.Clear();

        var saved = await FindAsync(searchId, visibility, cancellationToken).ConfigureAwait(false);

        return SearchWrite.Stored(saved!);
    }



    private Task<bool> IsNameTakenAsync
    (
        Guid ownerId,
        string normalizedName,
        Guid? searchId,
        CancellationToken cancellationToken
    )
    {
        // Serves: the rule that an owner has a name once. Uses the unique index on search_matrix
        // (owner_id, normalized_name).
        return _context
            .SearchMatrices
            .AnyAsync(held => held.OwnerId == ownerId && held.NormalizedName == normalizedName && held.Id != searchId, cancellationToken);
    }



    /// <summary>
    /// The first thing the definition names that the owner's search cannot name, in the order of
    /// the fields, or <see langword="null"/> when it names nothing of the kind.
    /// </summary>
    private async Task<SearchWrite?> UnknownChoiceAsync
    (
        Guid ownerId,
        SearchDefinition definition,
        CancellationToken cancellationToken
    )
    {
        var resortIds = definition.ResortIds;
        var airportIds = definition.DepartureAirportIds;
        var recipientIds = definition.RecipientIds;

        var knownResorts = await _context
            .Resorts
            .Where(resort => resortIds.Contains(resort.Id))
            .Select(resort => resort.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var knownAirports = await _context
            .Airports
            .Where(airport => airportIds.Contains(airport.Id))
            .Select(airport => airport.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var knownRecipients = await _context
            .Recipients
            .Where(recipient => recipient.OwnerId == ownerId && recipientIds.Contains(recipient.Id))
            .Select(recipient => recipient.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var valueIds = FiltersOf(definition)
            .Select(filter => filter.Id)
            .ToList();
        var kinds = await _context
            .VocabularyValues
            .Where(value => valueIds.Contains(value.Id))
            .ToDictionaryAsync(value => value.Id, value => value.Kind, cancellationToken)
            .ConfigureAwait(false);

        var unknown = resortIds
            .Select(id => (Field: nameof(SearchDefinition.ResortIds), Id: id, IsKnown: knownResorts.Contains(id)))
            .Concat(airportIds.Select(id => (Field: nameof(SearchDefinition.DepartureAirportIds), Id: id, IsKnown: knownAirports.Contains(id))))
            .Concat(FiltersOf(definition).Select(filter => (filter.Field, filter.Id, IsKnown: kinds.TryGetValue(filter.Id, out var kind) && kind == filter.Kind)))
            .Concat(recipientIds.Select(id => (Field: nameof(SearchDefinition.RecipientIds), Id: id, IsKnown: knownRecipients.Contains(id))))
            .FirstOrDefault(choice => !choice.IsKnown);

        return unknown.Field is null
            ? null
            : SearchWrite.ChoiceUnknown(unknown.Field, unknown.Id);
    }



    /// <summary>The rows a search names now, as tracked rows.</summary>
    private async Task<Links> LinksOfAsync(Guid searchId, CancellationToken cancellationToken)
    {
        // Serves: everything one search names, to change. Each uses the unique index of its table,
        // which leads with the search.
        return new Links
        (
            await _context.SearchResorts.Where(link => link.SearchMatrixId == searchId).ToListAsync(cancellationToken).ConfigureAwait(false),
            await _context.SearchDepartureAirports.Where(link => link.SearchMatrixId == searchId).ToListAsync(cancellationToken).ConfigureAwait(false),
            await _context.SearchRoomFilters.Where(link => link.SearchMatrixId == searchId).ToListAsync(cancellationToken).ConfigureAwait(false),
            await _context.SearchRecipients.Where(link => link.SearchMatrixId == searchId).ToListAsync(cancellationToken).ConfigureAwait(false)
        );
    }



    /// <summary>
    /// Puts into the context the rows the definition names and the search does not, and takes out
    /// the rows the search names and the definition does not. A row named twice is one row.
    /// </summary>
    private void LinkRows(Guid searchId, SearchDefinition definition, Links links)
    {
        Sync
        (
            _context.SearchResorts,
            links.Resorts,
            definition.ResortIds,
            link => link.ResortId,
            id => new SearchResort { Id = Guid.NewGuid(), SearchMatrixId = searchId, ResortId = id }
        );
        Sync
        (
            _context.SearchDepartureAirports,
            links.Airports,
            definition.DepartureAirportIds,
            link => link.AirportId,
            id => new SearchDepartureAirport { Id = Guid.NewGuid(), SearchMatrixId = searchId, AirportId = id }
        );
        Sync
        (
            _context.SearchRoomFilters,
            links.Filters,
            FiltersOf(definition).Select(filter => filter.Id),
            link => link.VocabularyValueId,
            id => new SearchRoomFilter { Id = Guid.NewGuid(), SearchMatrixId = searchId, VocabularyValueId = id }
        );
        Sync
        (
            _context.SearchRecipients,
            links.Recipients,
            definition.RecipientIds,
            link => link.RecipientId,
            id => new SearchRecipient { Id = Guid.NewGuid(), SearchMatrixId = searchId, RecipientId = id }
        );
    }



    private static void Sync<TLink>
    (
        DbSet<TLink> rows,
        List<TLink> held,
        IEnumerable<Guid> wanted,
        Func<TLink, Guid> idOf,
        Func<Guid, TLink> create
    )
        where TLink : class
    {
        var wantedIds = wanted.ToHashSet();
        var heldIds = held
            .Select(idOf)
            .ToHashSet();

        rows.RemoveRange(held.Where(link => !wantedIds.Contains(idOf(link))));
        rows.AddRange
        (
            wantedIds
                .Where(id => !heldIds.Contains(id))
                .Select(create)
        );
    }



    /// <summary>The room values a definition filters by, each with its list and the kind the list holds.</summary>
    private static IEnumerable<(string Field, Guid Id, VocabularyKind Kind)> FiltersOf(SearchDefinition definition)
    {
        return definition.RoomLevelIds.Select(id => (nameof(SearchDefinition.RoomLevelIds), id, VocabularyKind.RoomLevel))
            .Concat(definition.RoomViewIds.Select(id => (nameof(SearchDefinition.RoomViewIds), id, VocabularyKind.RoomView)))
            .Concat(definition.RoomTypeIds.Select(id => (nameof(SearchDefinition.RoomTypeIds), id, VocabularyKind.RoomType)))
            .Concat(definition.MustHaveFeatureIds.Select(id => (nameof(SearchDefinition.MustHaveFeatureIds), id, VocabularyKind.RoomFeature)));
    }



    /// <summary>Copies the values of a definition that live on the search's own row, except its name.</summary>
    private static void Apply(SearchMatrix search, SearchDefinition definition)
    {
        search.Brand = definition.Brand;
        search.NightCount = definition.NightCount;
        search.AdultCount = definition.AdultCount;
        search.ChildCount = definition.ChildCount;
        search.InfantCount = definition.InfantCount;
        search.WindowKind = definition.WindowKind;
        search.RecurringFirstMonth = definition.RecurringFirstMonth;
        search.RecurringFirstDay = definition.RecurringFirstDay;
        search.RecurringLastMonth = definition.RecurringLastMonth;
        search.RecurringLastDay = definition.RecurringLastDay;
        search.FirstCheckIn = definition.FirstCheckIn;
        search.LastCheckIn = definition.LastCheckIn;
        search.IncludeFlights = definition.IncludeFlights;
        search.Cabin = definition.Cabin;
        search.MaxTotalAmount = definition.MaxTotalAmount;
        search.MaxDriveMinutes = definition.MaxDriveMinutes;
        search.MaxFlightMinutes = definition.MaxFlightMinutes;
        search.MaxStopCount = definition.MaxStopCount;
        search.RunOrder = definition.RunOrder;
    }



    /// <summary>
    /// The searches that are seen and match the filter, unordered.
    /// </summary>
    private IQueryable<SearchMatrix> Matching(Visibility visibility, SearchFilter filter)
    {
        var matching = _context
            .SearchMatrices
            .AsNoTracking()
            .Where(visibility.Searches());

        if (filter.Status is { } status)
        {
            matching = matching.Where(search => search.Status == status);
        }

        // Serves: one owner's searches, by the unique index on search_matrix (owner_id, normalized_name).
        if (filter.OwnerId is { } owner)
        {
            matching = matching.Where(search => search.OwnerId == owner);
        }

        if (string.IsNullOrWhiteSpace(filter.Find))
        {
            return matching;
        }

        // Case is ignored on every column. The codes and the normalized name have a binary
        // collation and the other names the database's own, so both sides are made upper case:
        // the same on any database.
        var text = filter
            .Find
            .Trim()
            .ToUpperInvariant();

        var resortIds = _context
            .Resorts
            .Where
            (
                resort => resort.Code.ToUpper().Contains(text)
                    || resort.Name.ToUpper().Contains(text)
                    || (resort.ShortName != null && resort.ShortName.ToUpper().Contains(text))
            )
            .Select(resort => resort.Id);
        var airportIds = _context
            .Airports
            .Where
            (
                airport => airport.Code.ToUpper().Contains(text)
                    || airport.Name.ToUpper().Contains(text)
                    || airport.City.ToUpper().Contains(text)
            )
            .Select(airport => airport.Id);

        return matching.Where
        (
            search => search.NormalizedName.Contains(text)
                || _context.SearchResorts.Any(link => link.SearchMatrixId == search.Id && resortIds.Contains(link.ResortId))
                || (search.IncludeFlights && _context.SearchDepartureAirports.Any(link => link.SearchMatrixId == search.Id && airportIds.Contains(link.AirportId)))
        );
    }



    /// <summary>
    /// The searches as they are given back, in the order of <paramref name="searches"/>, with the
    /// rows each one names. A listed one also names its resorts and departure airports in words.
    /// </summary>
    private async Task<List<SearchResponse>> ResponsesOfAsync(List<SearchMatrix> searches, bool isListed, CancellationToken cancellationToken)
    {
        var ids = searches
            .Select(search => search.Id)
            .ToList();

        // Serves: everything a page of searches names. Each uses the unique index of its table,
        // which leads with the search. A resort is offline as the list of resorts says it
        // (ReferenceDataStore): its open span, by the index on resort_span (resort_id, eff_date).
        var resorts = await _context
            .SearchResorts
            .AsNoTracking()
            .Where(link => ids.Contains(link.SearchMatrixId))
            .Join
            (
                _context.Resorts,
                link => link.ResortId,
                resort => resort.Id,
                (link, resort) => new NamedResort
                (
                    link.SearchMatrixId,
                    resort.Id,
                    resort.Code,
                    resort.ShortName ?? resort.Name,
                    _context.ResortSpans.Any(span => span.ResortId == resort.Id && span.EndDate == ResortSpan.OpenEnd && span.Status == ResortSpanStatus.Offline)
                )
            )
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var airports = await _context
            .SearchDepartureAirports
            .AsNoTracking()
            .Where(link => ids.Contains(link.SearchMatrixId))
            .Join(_context.Airports, link => link.AirportId, airport => airport.Id, (link, airport) => new Named(link.SearchMatrixId, airport.Id, airport.Code))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var filters = await _context
            .SearchRoomFilters
            .AsNoTracking()
            .Where(link => ids.Contains(link.SearchMatrixId))
            .Join(_context.VocabularyValues, link => link.VocabularyValueId, value => value.Id, (link, value) => new Filter(link.SearchMatrixId, value.Id, value.Kind, value.Value))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        var recipients = await _context
            .SearchRecipients
            .AsNoTracking()
            .Where(link => ids.Contains(link.SearchMatrixId))
            .Join(_context.Recipients, link => link.RecipientId, recipient => recipient.Id, (link, recipient) => new Named(link.SearchMatrixId, recipient.Id, recipient.Address))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var named = new Rows(resorts.ToLookup(row => row.SearchId), airports.ToLookup(row => row.SearchId), filters.ToLookup(row => row.SearchId), recipients.ToLookup(row => row.SearchId));

        return searches
            .Select(search => isListed ? RowOf(search, named) : ResponseOf(search, named))
            .ToList();
    }



    /// <summary>A search as the list gives it: with the names of its resorts and the codes of its airports.</summary>
    private static SearchResponse RowOf(SearchMatrix search, Rows named)
    {
        return ResponseOf(search, named) with
        {
            Resorts = ByCode(named.Resorts[search.Id])
                .Select(resort => new SearchResortResponse(resort.Name, resort.IsOffline))
                .ToList(),
            DepartureAirportCodes = search.IncludeFlights
                ? InOrder(named.Airports[search.Id])
                    .Select(airport => airport.Text)
                    .ToList()
                : [],
        };
    }



    private static SearchResponse ResponseOf(SearchMatrix search, Rows named)
    {
        var filters = named.Filters[search.Id].ToList();
        var flights = search.IncludeFlights;

        return new SearchResponse
        (
            search.Id,
            search.OwnerId,
            search.Status,
            search.Version,
            new SearchDefinition
            {
                Name = search.Name,
                Brand = search.Brand,
                ResortIds = ByCode(named.Resorts[search.Id])
                    .Select(resort => resort.Id)
                    .ToList(),
                NightCount = search.NightCount,
                AdultCount = search.AdultCount,
                ChildCount = search.ChildCount,
                InfantCount = search.InfantCount,
                WindowKind = search.WindowKind,
                RecurringFirstMonth = search.RecurringFirstMonth,
                RecurringFirstDay = search.RecurringFirstDay,
                RecurringLastMonth = search.RecurringLastMonth,
                RecurringLastDay = search.RecurringLastDay,
                FirstCheckIn = search.FirstCheckIn,
                LastCheckIn = search.LastCheckIn,
                IncludeFlights = flights,
                Cabin = flights ? search.Cabin : null,
                DepartureAirportIds = flights ? IdsOf(named.Airports[search.Id]) : [],
                RoomLevelIds = IdsOf(filters, VocabularyKind.RoomLevel),
                RoomViewIds = IdsOf(filters, VocabularyKind.RoomView),
                RoomTypeIds = IdsOf(filters, VocabularyKind.RoomType),
                MustHaveFeatureIds = IdsOf(filters, VocabularyKind.RoomFeature),
                MaxTotalAmount = search.MaxTotalAmount,
                MaxDriveMinutes = search.MaxDriveMinutes,
                MaxFlightMinutes = flights ? search.MaxFlightMinutes : null,
                MaxStopCount = flights ? search.MaxStopCount : null,
                RecipientIds = IdsOf(named.Recipients[search.Id]),
                RunOrder = search.RunOrder,
            }
        );
    }



    /// <summary>The ids of rows, in the order of what they are known by.</summary>
    private static List<Guid> IdsOf(IEnumerable<Named> rows)
    {
        return InOrder(rows)
            .Select(row => row.Id)
            .ToList();
    }



    /// <summary>The ids of the values of one vocabulary, in the order of the values.</summary>
    private static List<Guid> IdsOf(List<Filter> filters, VocabularyKind kind)
    {
        return filters
            .Where(filter => filter.Kind == kind)
            .OrderBy(filter => filter.Value, StringComparer.Ordinal)
            .Select(filter => filter.Id)
            .ToList();
    }



    private static IOrderedEnumerable<Named> InOrder(IEnumerable<Named> rows)
    {
        return rows.OrderBy(row => row.Text, StringComparer.Ordinal);
    }



    private static IOrderedEnumerable<NamedResort> ByCode(IEnumerable<NamedResort> resorts)
    {
        return resorts.OrderBy(resort => resort.Code, StringComparer.Ordinal);
    }



    /// <summary>A row one search names, with the text it is ordered by: a code or an address.</summary>
    private sealed record Named(Guid SearchId, Guid Id, string Text);



    /// <summary>A resort one search names, with the name lists use and whether the site has stopped listing it.</summary>
    private sealed record NamedResort(Guid SearchId, Guid Id, string Code, string Name, bool IsOffline);



    /// <summary>A vocabulary value one search filters by.</summary>
    private sealed record Filter(Guid SearchId, Guid Id, VocabularyKind Kind, string Value);



    /// <summary>The rows one search names, as tracked rows.</summary>
    private sealed record Links
    (
        List<SearchResort> Resorts,
        List<SearchDepartureAirport> Airports,
        List<SearchRoomFilter> Filters,
        List<SearchRecipient> Recipients
    );



    /// <summary>Everything a page of searches names, by search.</summary>
    private sealed record Rows
    (
        ILookup<Guid, NamedResort> Resorts,
        ILookup<Guid, Named> Airports,
        ILookup<Guid, Filter> Filters,
        ILookup<Guid, Named> Recipients
    );
}
