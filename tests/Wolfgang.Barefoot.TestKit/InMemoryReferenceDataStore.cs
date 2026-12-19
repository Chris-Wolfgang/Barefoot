using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Reference data held in memory, for tests of the service that reads it. Like the real store it
/// lists by code, pages by cursor, and leaves the number of searches out unless it is asked for.
/// </summary>
public sealed class InMemoryReferenceDataStore : IReferenceDataStore
{
    private readonly List<AirportResponse> _airports = [];

    private readonly List<ResortResponse> _resorts = [];



    /// <summary>When the reference data was last refreshed, or <see langword="null"/> for never.</summary>
    public DateTimeOffset? LastRefresh { get; set; }



    /// <summary>
    /// Adds an airport. Its number of searches is given out only to a caller who asks for the counts.
    /// </summary>
    /// <param name="airport">The airport.</param>
    public void Hold(AirportResponse airport)
    {
        ArgumentNullException.ThrowIfNull(airport);

        _airports.Add(airport);
    }



    /// <summary>
    /// Adds a resort. Its number of searches is given out only to a caller who asks for the counts.
    /// </summary>
    /// <param name="resort">The resort.</param>
    public void Hold(ResortResponse resort)
    {
        ArgumentNullException.ThrowIfNull(resort);

        _resorts.Add(resort);
    }



    /// <inheritdoc />
    public Task<Page<AirportResponse>> ListAirportsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = _airports
            .Where(airport => Holds(find, airport.Code, airport.Name, airport.City))
            .Select(airport => withSearchCounts ? airport with { SearchCount = airport.SearchCount ?? 0 } : airport with { SearchCount = null });

        return Task.FromResult(PageOf(matching, query, airport => airport.Code, airport => airport.Id));
    }



    /// <inheritdoc />
    public Task<Page<ResortResponse>> ListResortsAsync
    (
        string? find,
        PageQuery query,
        bool withSearchCounts,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var matching = _resorts
            .Where(resort => Holds(find, resort.Code, resort.Name, resort.ShortName, resort.Island))
            .Select(resort => withSearchCounts ? resort with { SearchCount = resort.SearchCount ?? 0 } : resort with { SearchCount = null });

        return Task.FromResult(PageOf(matching, query, resort => resort.Code, resort => resort.Id));
    }



    /// <inheritdoc />
    /// <remarks>A stored change raises the airport's version by one, as the database does.</remarks>
    public Task<ReferenceWrite<AirportResponse>> ChangeAirportZoneAsync
    (
        Guid id,
        long version,
        string timeZoneId,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(timeZoneId);
        cancellationToken.ThrowIfCancellationRequested();

        var index = _airports.FindIndex(airport => airport.Id == id);

        if (index < 0)
        {
            return Task.FromResult(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.NotFound));
        }

        if (_airports[index].Version != version)
        {
            return Task.FromResult(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Stale));
        }

        var changed = _airports[index] with
        {
            TimeZoneId = timeZoneId,
            Version = version + 1,
        };
        _airports[index] = changed;

        return Task.FromResult(new ReferenceWrite<AirportResponse>(ReferenceWriteOutcome.Done, changed));
    }



    /// <inheritdoc />
    /// <remarks>A stored change raises the resort's version by one, as the database does.</remarks>
    public Task<ReferenceWrite<ResortResponse>> ChangeResortAsync
    (
        Guid id,
        long version,
        ResortEdit edit,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(edit);
        cancellationToken.ThrowIfCancellationRequested();

        var index = _resorts.FindIndex(resort => resort.Id == id);

        if (index < 0)
        {
            return Task.FromResult(new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.NotFound));
        }

        if (_resorts[index].Version != version)
        {
            return Task.FromResult(new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.Stale));
        }

        var changed = _resorts[index] with
        {
            ShortName = edit.ShortName,
            DriveMinutes = edit.DriveMinutes,
            Version = version + 1,
        };
        _resorts[index] = changed;

        return Task.FromResult(new ReferenceWrite<ResortResponse>(ReferenceWriteOutcome.Done, changed));
    }



    /// <inheritdoc />
    public Task<DateTimeOffset?> ReadLastRefreshAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(LastRefresh);
    }



    /// <summary>
    /// Whether one of the texts contains what is looked for, whatever its case; everything does when
    /// nothing is.
    /// </summary>
    private static bool Holds(string? find, params string?[] texts)
    {
        return string.IsNullOrWhiteSpace(find)
            || texts.Any(text => text is not null && text.Contains(find.Trim(), StringComparison.OrdinalIgnoreCase));
    }



    /// <summary>
    /// One page of rows ordered by their code, fetched the way a store fetches them: from the
    /// cursor onwards in the direction it points, one row more than the page holds.
    /// </summary>
    private static Page<T> PageOf<T>
    (
        IEnumerable<T> rows,
        PageQuery query,
        Func<T, string> codeOf,
        Func<T, Guid> idOf
    )
    {
        var all = rows.ToList();
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);

        var beyond = cursor is null
            ? all
            : all.Where(row => Math.Sign(string.CompareOrdinal(codeOf(row), cursor.SortValue)) == (ascending ? 1 : -1));

        var ordered = ascending
            ? beyond.OrderBy(codeOf, StringComparer.Ordinal)
            : beyond.OrderByDescending(codeOf, StringComparer.Ordinal);

        return PageSlice.Of
        (
            query,
            ordered
                .Take(query.Size + 1)
                .ToList(),
            all.Count,
            row => (codeOf(row), idOf(row))
        );
    }
}
