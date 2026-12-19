using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// What a run found for one search, as rows compared with the run a digest compares with: what the
/// Results screen and the Dashboard both read (DESIGN §12).
/// </summary>
public sealed class SearchRunResults
{
    private readonly IResultStore _store;

    private readonly IDigestSource _source;



    /// <summary>
    /// Makes the reader.
    /// </summary>
    /// <param name="store">Finds a search's part of a run.</param>
    /// <param name="source">Reads what a run found for a search.</param>
    public SearchRunResults(IResultStore store, IDigestSource source)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(source);

        _store = store;
        _source = source;
    }



    /// <summary>
    /// What a search's part of a run found, compared with the run before it.
    /// </summary>
    /// <param name="searchRunId">The id of the search's part of the run.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="null"/> when there is no such part, or its search is not seen.
    /// </returns>
    public async Task<SearchRunFound?> ReadAsync(Guid searchRunId, Visibility visibility, CancellationToken cancellationToken)
    {
        var found = await _store.FindSearchRunAsync(searchRunId, visibility, cancellationToken).ConfigureAwait(false);

        if (found is not { } run)
        {
            return null;
        }

        return await ReadAsync(_source, run.RunId, run.SearchId, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// What a search found on a run, compared with the run before it: the one rule the Results
    /// screen, the Dashboard and the totals stored when a search is completed all read by.
    /// </summary>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns><see langword="null"/> when the search is not part of the run.</returns>
    internal static async Task<SearchRunFound?> ReadAsync
    (
        IDigestSource source,
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var search = await source.ReadSearchAsync(runId, searchId, cancellationToken).ConfigureAwait(false);

        if (search is null)
        {
            return null;
        }

        var previousRunId = await source.ReadPreviousRunAsync(runId, searchId, cancellationToken).ConfigureAwait(false);
        var previousSearch = previousRunId is { } earlier
            ? await source.ReadSearchAsync(earlier, searchId, cancellationToken).ConfigureAwait(false)
            : null;

        if (previousRunId is not { } previousRun || previousSearch is null)
        {
            var alone = await RowsOfAsync(source, runId, search, PreviousTotals.NoPreviousRun, cancellationToken).ConfigureAwait(false);

            return new SearchRunFound(search, alone, Previous: null);
        }

        // The run before is looked at under the search's filters as they are now, as a digest does.
        var before = await RowsOfAsync(source, previousRun, search, PreviousTotals.NoPreviousRun, cancellationToken).ConfigureAwait(false);
        var cheapestBefore = before
            .Where(row => row.MatchesFilters)
            .Select(row => (decimal?)row.TotalAmount)
            .Min();
        var rows = await RowsOfAsync(source, runId, search, ResultRows.TotalsOf(before), cancellationToken).ConfigureAwait(false);

        return new SearchRunFound(search, rows, new PreviousRun(previousSearch.RunStartedUtc, cheapestBefore));
    }



    /// <summary>
    /// The summary of what a search found on a run: the cheapest total and its change that the
    /// Dashboard and the searches list show.
    /// </summary>
    /// <param name="found">What the run found for the search.</param>
    internal static ResultSummaryResponse SummaryOf(SearchRunFound found)
    {
        return ResultSummary.Of(found.Rows, found.Previous, offlineResorts: []);
    }



    /// <summary>
    /// The summary of what a search's part of a run found, compared with the run before it: the
    /// cheapest total and its change that the Dashboard and the searches list show.
    /// </summary>
    /// <param name="searchRunId">The id of the search's part of the run.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// <see langword="null"/> when there is no such part, or its search is not seen.
    /// </returns>
    public async Task<ResultSummaryResponse?> ReadSummaryAsync(Guid searchRunId, Visibility visibility, CancellationToken cancellationToken)
    {
        var found = await ReadAsync(searchRunId, visibility, cancellationToken).ConfigureAwait(false);

        return found is null
            ? null
            : SummaryOf(found);
    }



    private static async Task<IReadOnlyList<ResultRowResponse>> RowsOfAsync
    (
        IDigestSource source,
        Guid runId,
        DigestSearch search,
        PreviousTotals previous,
        CancellationToken cancellationToken
    )
    {
        var rooms = await source.ReadRoomsAsync(runId, search.SearchId, cancellationToken).ConfigureAwait(false);
        var fares = await source.ReadFaresAsync(runId, search.SearchId, cancellationToken).ConfigureAwait(false);

        return ResultRows.Of(search, rooms, fares, previous);
    }
}
