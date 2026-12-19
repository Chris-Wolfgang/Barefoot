using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Searches;

/// <summary>
/// The searches as the API serves them: <see cref="SearchService"/>, with each search on a page of
/// the list given its last run (DESIGN §4; Barefoot#73). Every other call is the inner service's.
/// </summary>
/// <remarks>
/// The latest runs of a page are read at once (<see cref="IDashboardStore.ReadLatestAsync"/>); each
/// becomes the row the Dashboard's Recent results would show for it (<see cref="RecentResults.RowOf"/>),
/// so the cheapest total and its change are the ones the Results screen and the digest show. What a
/// run found is read for each search on the page that was looked up on its last run.
/// </remarks>
public sealed class SearchListService : ISearchService
{
    private readonly SearchService _inner;

    private readonly IDashboardStore _store;

    private readonly SearchRunResults _results;

    private readonly ICaller _caller;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="inner">Reads and edits searches.</param>
    /// <param name="store">Reads the latest run of each search.</param>
    /// <param name="results">Finds a search's part of a run.</param>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="caller">Who the work is done for.</param>
    public SearchListService
    (
        SearchService inner,
        IDashboardStore store,
        IResultStore results,
        IDigestSource source,
        ICaller caller
    )
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(caller);

        _inner = inner;
        _store = store;
        // SearchRunResults refuses a missing source under the same parameter name.
        _results = new SearchRunResults(results, source);
        _caller = caller;
    }



    /// <inheritdoc />
    /// <remarks>
    /// Each search that took part in a run has <see cref="SearchResponse.LastRun"/>; a search that
    /// never did has none.
    /// </remarks>
    public async Task<Page<SearchResponse>> ListAsync
    (
        SearchFilter filter,
        PageRequest page,
        CancellationToken cancellationToken
    )
    {
        var listed = await _inner.ListAsync(filter, page, cancellationToken).ConfigureAwait(false);
        var ids = listed
            .Items
            .Select(search => search.Id)
            .ToList();
        var latest = await _store.ReadLatestAsync(ids, cancellationToken).ConfigureAwait(false);
        var bySearch = latest.ToDictionary(facts => facts.SearchId);
        var seen = Visibility.Of(_caller.PersonId, _caller.Roles);
        var items = new List<SearchResponse>(listed.Items.Count);

        foreach (var search in listed.Items)
        {
            items.Add
            (
                bySearch.TryGetValue(search.Id, out var facts)
                    ? search with { LastRun = await LastRunOfAsync(facts, seen, cancellationToken).ConfigureAwait(false) }
                    : search
            );
        }

        return listed with { Items = items };
    }



    /// <inheritdoc />
    public Task<SearchResponse> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        return _inner.GetAsync(id, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> CreateAsync
    (
        SearchDefinition definition,
        Guid? ownerId,
        CancellationToken cancellationToken
    )
    {
        return _inner.CreateAsync(definition, ownerId, cancellationToken);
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
        return _inner.UpdateAsync(id, version, definition, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> ActivateAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _inner.ActivateAsync(id, version, cancellationToken);
    }



    /// <inheritdoc />
    public Task<SearchResponse> DeactivateAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _inner.DeactivateAsync(id, version, cancellationToken);
    }



    /// <inheritdoc />
    public Task DeleteAsync
    (
        Guid id,
        long version,
        CancellationToken cancellationToken
    )
    {
        return _inner.DeleteAsync(id, version, cancellationToken);
    }



    private async Task<SearchLastRunResponse> LastRunOfAsync
    (
        SearchRunFacts facts,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        var summary = facts.SkipReason is null
            ? await _results.ReadSummaryAsync(facts.SearchRunId, visibility, cancellationToken).ConfigureAwait(false)
            : null;
        var row = RecentResults.RowOf(facts, summary);

        return new SearchLastRunResponse
        (
            row.SearchRunId,
            row.RunStartedUtc,
            row.Status,
            row.CheapestTotalAmount,
            row.ChangeAmount
        );
    }
}
