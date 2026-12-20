using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// Stores the totals of a search's part of a run when the search is completed for the run, so the
/// searches list and the Dashboard read them for a whole page at once (Barefoot#828). The totals
/// are worked out by the rule the Results screen reads by (<see cref="SearchRunResults"/>).
/// </summary>
public sealed class SearchRunTotals
{
    private readonly IDigestSource _source;

    private readonly IDigestStore _store;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="source">Reads what a run found for a search.</param>
    /// <param name="store">Stores the totals.</param>
    public SearchRunTotals(IDigestSource source, IDigestStore store)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(store);

        _source = source;
        _store = store;
    }



    /// <summary>
    /// Works out and stores the totals of a search's part of a run, in place of any it had. A
    /// search the run left out, or that is not part of the run, gets none.
    /// </summary>
    /// <param name="runId">The run.</param>
    /// <param name="searchId">The search.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>Whether totals were stored.</returns>
    public async Task<bool> StoreAsync
    (
        Guid runId,
        Guid searchId,
        CancellationToken cancellationToken
    )
    {
        var found = await SearchRunResults.ReadAsync(_source, runId, searchId, cancellationToken).ConfigureAwait(false);

        if (found is null || found.Search.SkipReason is not null)
        {
            return false;
        }

        var summary = SearchRunResults.SummaryOf(found);
        var totals = new PartTotals
        (
            summary.CheapestTotal?.TotalAmount,
            summary.ChangeAmount,
            found.Search.SearchVersion
        );

        return await _store.StoreTotalsAsync(runId, searchId, totals, cancellationToken).ConfigureAwait(false);
    }
}
