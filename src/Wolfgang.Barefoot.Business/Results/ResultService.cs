using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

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

    private readonly IDigestSource _source;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads the runs of a search.</param>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="caller">Who the work is done for.</param>
    public ResultService
    (
        IResultStore store,
        IDigestSource source,
        ICaller caller
    )
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(caller);

        _store = store;
        _source = source;
        _caller = caller;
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
        var query = Resolve(page, ResultLists.RunFields, ResultLists.LatestFirst);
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
        var query = Resolve(page, ResultLists.RowFields, ResultLists.CheapestFirst);
        var found = await ReadAsync(searchRunId, cancellationToken).ConfigureAwait(false);
        var text = find?.Trim() ?? "";

        var listed = found
            .Rows
            .Where(row => (scope == ResultScope.Everything || row.MatchesFilters) && IsFound(row, text))
            .ToList();

        return KeysetSlice.Of(listed, query, row => (SortValueOf(row, query.Sort.Field), row.Id));
    }



    /// <inheritdoc />
    /// <exception cref="NotSupportedException">Always: the flight options are not served yet (Barefoot#97).</exception>
    public Task<Page<FlightOptionResponse>> ListFlightOptionsAsync
    (
        Guid flightSetId,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        throw new NotSupportedException("The round trips of a flight set are not served yet (Barefoot#97).");
    }



    private static PageQuery Resolve(PageRequest page, IReadOnlyList<string> fields, PageSort fallback)
    {
        return PageQuery.TryResolve(page, fields, fallback, out var query)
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
    private async Task<RunFound> ReadAsync(Guid searchRunId, CancellationToken cancellationToken)
    {
        var run = await _store.FindSearchRunAsync(searchRunId, Seen, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.NotFound, searchRunId);
        var search = await _source.ReadSearchAsync(run.RunId, run.SearchId, cancellationToken).ConfigureAwait(false)
            ?? throw new ErrorCodeException(RunErrors.NotFound, searchRunId);

        var previousRunId = await _source.ReadPreviousRunAsync(run.RunId, run.SearchId, cancellationToken).ConfigureAwait(false);
        var previousSearch = previousRunId is { } earlier
            ? await _source.ReadSearchAsync(earlier, run.SearchId, cancellationToken).ConfigureAwait(false)
            : null;

        if (previousRunId is not { } previousRun || previousSearch is null)
        {
            var alone = await RowsOfAsync(run.RunId, search, PreviousTotals.NoPreviousRun, cancellationToken).ConfigureAwait(false);

            return new RunFound(search, alone, Previous: null);
        }

        // The run before is looked at under the search's filters as they are now, as a digest does.
        var before = await RowsOfAsync(previousRun, search, PreviousTotals.NoPreviousRun, cancellationToken).ConfigureAwait(false);
        var cheapestBefore = before
            .Where(row => row.MatchesFilters)
            .Select(row => (decimal?)row.TotalAmount)
            .Min();
        var rows = await RowsOfAsync(run.RunId, search, ResultRows.TotalsOf(before), cancellationToken).ConfigureAwait(false);

        return new RunFound(search, rows, new PreviousRun(previousSearch.RunStartedUtc, cheapestBefore));
    }



    private async Task<IReadOnlyList<ResultRowResponse>> RowsOfAsync
    (
        Guid runId,
        DigestSearch search,
        PreviousTotals previous,
        CancellationToken cancellationToken
    )
    {
        var rooms = await _source.ReadRoomsAsync(runId, search.SearchId, cancellationToken).ConfigureAwait(false);
        var fares = await _source.ReadFaresAsync(runId, search.SearchId, cancellationToken).ConfigureAwait(false);

        return ResultRows.Of(search, rooms, fares, previous);
    }



    /// <summary>
    /// What a run found for a search: the search as the run took it, the rows, and the run before.
    /// </summary>
    private sealed record RunFound
    (
        DigestSearch Search,
        IReadOnlyList<ResultRowResponse> Rows,
        PreviousRun? Previous
    );
}
