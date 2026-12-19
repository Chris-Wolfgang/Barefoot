using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;

namespace Wolfgang.Barefoot.Business.Dashboard;

/// <summary>
/// Makes the row of a search on a run for the Dashboard's Recent results and the searches list
/// (Barefoot#828): from the totals stored when the search was completed for the run, and only when
/// there are none, or the search was changed since, from what the run found.
/// </summary>
internal sealed class RecentRows
{
    private readonly SearchRunResults _results;



    /// <summary>
    /// Makes the rows' reader.
    /// </summary>
    /// <param name="results">Reads what a run found, for a part with no totals that hold.</param>
    public RecentRows(SearchRunResults results)
    {
        _results = results;
    }



    /// <summary>
    /// The row of a search on a run. A search the run left out reads nothing.
    /// </summary>
    /// <param name="facts">The search on the run, as stored.</param>
    /// <param name="visibility">Whose searches may be seen, for reading what the run found.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<RecentResultResponse> RowOfAsync
    (
        SearchRunFacts facts,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        if (facts.SkipReason is not null)
        {
            return RecentResults.RowOf(facts, summary: null);
        }

        // The store gives no totals for a search changed since they were worked out (SearchRunFacts.Totals).
        if (facts.Totals is { } totals)
        {
            return RecentResults.RowOfStored(facts, totals);
        }

        var summary = await _results.ReadSummaryAsync(facts.SearchRunId, visibility, cancellationToken).ConfigureAwait(false);

        return RecentResults.RowOf(facts, summary);
    }
}
