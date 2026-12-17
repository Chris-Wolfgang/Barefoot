using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// Reads what a run found for a search, for the caller (DESIGN §12, Results): what the caller sees
/// comes from who is signed in and the roles they hold (<see cref="Visibility.Of"/>). What a run
/// found is read as a digest reads it (<see cref="IDigestSource"/>), and compared with the run a
/// digest compares with.
/// </summary>
/// <remarks>
/// The rows of a run are worked out in memory and paged there (<see cref="KeysetSlice"/>): a total
/// is the room with its cheapest airfare, which no stored column holds.
/// </remarks>
public sealed class ResultService : IResultService
{
    private readonly IResultStore _store;

    private readonly SearchRunResults _results;

    private readonly ICaller _caller;

    private readonly ISettings _settings;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads the runs of a search.</param>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="caller">Who the work is done for.</param>
    /// <param name="settings">The settings, for the size of a page of flight options.</param>
    public ResultService
    (
        IResultStore store,
        IDigestSource source,
        ICaller caller,
        ISettings settings
    )
    {
        // Stryker disable once Statement : SearchRunResults refuses a missing store with the same ArgumentNullException for 'store', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(store);
        // Stryker disable once Statement : SearchRunResults refuses a missing source with the same ArgumentNullException for 'source', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(caller);
        ArgumentNullException.ThrowIfNull(settings);

        _store = store;
        _results = new SearchRunResults(store, source);
        _caller = caller;
        _settings = settings;
    }



    private Visibility Seen => Visibility.Of(_caller.PersonId, _caller.Roles);



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="PageErrors.Malformed"/>: the page asked for is not valid;
    /// <see cref="SearchStateErrors.NotFound"/>: there is no such search, or the caller does not see it.
    /// </exception>
    public async Task<Page<ResultRunResponse>> ListRunsAsync
    (
        Guid searchId,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        var query = Resolve(page, ResultLists.RunFields, ResultLists.LatestFirst, PageFilter.Of(searchId.ToString()));
        var runs = await _store.ReadRunsAsync(searchId, Seen, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(SearchStateErrors.NotFound, searchId);

        return KeysetSlice.Of(runs, query, run => (KeysetSlice.Instant(run.CapturedUtc), run.SearchRunId));
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such part of a run, or the caller does not see
    /// its search.
    /// </exception>
    public async Task<ResultSummaryResponse> GetSummaryAsync(Guid searchRunId, CancellationToken cancellationToken)
    {
        var found = await ReadAsync(searchRunId, cancellationToken).ConfigureAwait(false);

        return ResultSummary.Of
        (
            found.Rows,
            found.Previous,
            found
                .Search
                .Resorts
                .Where(resort => !resort.WasLookedUp)
                .Select(ResultRows.NameOf)
        );
    }



    /// <inheritdoc />
    /// <remarks>
    /// The rows can be ordered by <see cref="ResultLists.RowFields"/>. <paramref name="find"/> is
    /// compared with case ignored; blank text finds every row.
    /// </remarks>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PageErrors.Malformed"/>: the page asked for is not valid;
    /// <see cref="RunErrors.NotFound"/>: there is no such part of a run, or the caller does not see
    /// its search.
    /// </exception>
    public async Task<Page<ResultRowResponse>> ListAsync
    (
        Guid searchRunId,
        ResultScope scope,
        string? find,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        var query = Resolve(page, ResultLists.RowFields, ResultLists.CheapestFirst, PageFilter.Of(searchRunId.ToString(), scope.ToString(), find));
        var found = await ReadAsync(searchRunId, cancellationToken).ConfigureAwait(false);
        var text = find?.Trim() ?? "";

        var listed = found
            .Rows
            .Where(row => (scope == ResultScope.Everything || row.MatchesFilters) && IsFound(row, text))
            .ToList();

        return KeysetSlice.Of(listed, query, row => (SortValueOf(row, query.Sort.Field), row.Id));
    }



    /// <inheritdoc />
    /// <remarks>
    /// The round trips can be ordered by <see cref="ResultLists.FlightOptionFields"/>. A request that
    /// names no size gets the setting <see cref="ResultSettings.FlightOptionsPageSize"/>.
    /// </remarks>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PageErrors.Malformed"/>: the page asked for is not valid;
    /// <see cref="ResultErrors.FlightSetNotFound"/>: there is no such flight set, or the caller sees
    /// no search that wanted it.
    /// </exception>
    public async Task<Page<FlightOptionResponse>> ListFlightOptionsAsync
    (
        Guid flightSetId,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(page);

        var size = page.Size ?? await _settings
            .GetAsync(ResultSettings.FlightOptionsPageSize, cancellationToken)
            .ConfigureAwait(false);
        var query = Resolve(page with { Size = size }, ResultLists.FlightOptionFields, ResultLists.CheapestFareFirst, PageFilter.Of(flightSetId.ToString()));
        var options = await _store.ReadFlightOptionsAsync(flightSetId, Seen, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(ResultErrors.FlightSetNotFound, flightSetId);

        var answered = options
            .Select(FlightOptions.ResponseOf)
            .ToList();

        return KeysetSlice.Of(answered, query, option => (KeysetSlice.Amount(option.FareAmount), option.Id));
    }



    /// <summary>
    /// The page asked for, read and checked against the fields the list can be ordered by and
    /// against what the list is of and narrowed by: a cursor from another search, run or flight
    /// set, or from the rows narrowed another way, is refused, since the position and total it
    /// carries are not this list's.
    /// </summary>
    /// <exception cref="ErrorCodeException"><see cref="PageErrors.Malformed"/>: the page asked for is not valid.</exception>
    private static PageQuery Resolve(PageRequest page, IReadOnlyList<string> fields, PageSort fallback, string filter)
    {
        return PageQuery.TryResolve(page, fields, fallback, filter, out var query)
            ? query
            : throw new ErrorCodeException(PageErrors.Malformed);
    }



    private static bool IsFound(ResultRowResponse row, string text)
    {
        return text.Length == 0
            || row.ResortName.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.RoomName.Contains(text, StringComparison.OrdinalIgnoreCase);
    }



    private static string SortValueOf(ResultRowResponse row, string field)
    {
        return field switch
        {
            ResultLists.RoomAmount => KeysetSlice.Amount(row.RoomAmount),
            ResultLists.CheckIn => KeysetSlice.Date(row.CheckIn),
            ResultLists.ResortName => row.ResortName.ToUpperInvariant(),
            _ => KeysetSlice.Amount(row.TotalAmount),
        };
    }



    /// <summary>
    /// What a run found for a search, as rows compared with the run a digest compares with.
    /// </summary>
    /// <exception cref="ErrorCodeException">
    /// <see cref="RunErrors.NotFound"/>: there is no such part of a run, or the caller does not see
    /// its search.
    /// </exception>
    private async Task<SearchRunFound> ReadAsync(Guid searchRunId, CancellationToken cancellationToken)
    {
        return await _results.ReadAsync(searchRunId, Seen, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.NotFound, searchRunId);
    }
}
