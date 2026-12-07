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

        var responses = await ResponsesOfAsync([search], cancellationToken).ConfigureAwait(false);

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
        // search_matrix (owner_id, normalized_name); there a name is one search, and the id only
        // breaks the ties of the list of every owner.
        var fetched = await Keyset
            .FromCursor(matching, query, search => search.NormalizedName, search => search.Id)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            await ResponsesOfAsync(fetched, cancellationToken).ConfigureAwait(false),
            total,
            search => (SearchMatrix.NormalizeName(search.Definition.Name), search.Id)
        );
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
    /// rows each one names.
    /// </summary>
    private async Task<List<SearchResponse>> ResponsesOfAsync(List<SearchMatrix> searches, CancellationToken cancellationToken)
    {
        var ids = searches
            .Select(search => search.Id)
            .ToList();

        // Serves: everything a page of searches names. Each uses the unique index of its table,
        // which leads with the search.
        var resorts = await _context
            .SearchResorts
            .AsNoTracking()
            .Where(link => ids.Contains(link.SearchMatrixId))
            .Join(_context.Resorts, link => link.ResortId, resort => resort.Id, (link, resort) => new Named(link.SearchMatrixId, resort.Id, resort.Code))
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
            .Select(search => ResponseOf(search, named))
            .ToList();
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
                ResortIds = IdsOf(named.Resorts[search.Id]),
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
        return rows
            .OrderBy(row => row.Text, StringComparer.Ordinal)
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



    /// <summary>A row one search names, with the text it is ordered by: a code or an address.</summary>
    private sealed record Named(Guid SearchId, Guid Id, string Text);



    /// <summary>A vocabulary value one search filters by.</summary>
    private sealed record Filter(Guid SearchId, Guid Id, VocabularyKind Kind, string Value);



    /// <summary>Everything a page of searches names, by search.</summary>
    private sealed record Rows
    (
        ILookup<Guid, Named> Resorts,
        ILookup<Guid, Named> Airports,
        ILookup<Guid, Filter> Filters,
        ILookup<Guid, Named> Recipients
    );
}
