using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Dashboard;

/// <summary>
/// Turns one search on one run, as stored, into a row of the Dashboard's Recent results list
/// (DESIGN §12).
/// </summary>
public static class RecentResults
{
    /// <summary>
    /// The row of a search on a run.
    /// </summary>
    /// <param name="facts">The search on the run, as stored.</param>
    /// <param name="summary">
    /// What the run found for the search, or <see langword="null"/> when the run left the search out
    /// or its results cannot be read.
    /// </param>
    /// <returns>
    /// The row. A search the run left out has no part to open, no total and the skip reason as its
    /// note; a failed run the worker stopped gives a plain note on what went wrong with the site
    /// (<see cref="FailedRunNotes"/>), never the worker's own reason, which is for an Admin. While the run is in progress there is no
    /// change and no duration. The duration runs from the run's start to the last of the search's
    /// lookups, in whole minutes rounded up.
    /// </returns>
    public static RecentResultResponse RowOf(SearchRunFacts facts, ResultSummaryResponse? summary)
    {
        ArgumentNullException.ThrowIfNull(facts);

        return RowOf(facts, summary?.CheapestTotal?.TotalAmount, summary?.ChangeAmount);
    }



    /// <summary>
    /// The row of a search on a run, from the totals stored for its part of the run
    /// (Barefoot#828), read as <see cref="RowOf(SearchRunFacts, ResultSummaryResponse?)"/> reads a
    /// summary: no change while the run is in progress.
    /// </summary>
    /// <param name="facts">The search on the run, as stored.</param>
    /// <param name="totals">The totals stored for the search's part of the run.</param>
    public static RecentResultResponse RowOfStored(SearchRunFacts facts, PartTotals totals)
    {
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(totals);

        return RowOf(facts, totals.CheapestTotalAmount, totals.ChangeAmount);
    }



    private static RecentResultResponse RowOf(SearchRunFacts facts, decimal? cheapestTotalAmount, decimal? changeAmount)
    {
        var skipped = facts.SkipReason is not null;
        var over = facts.Outcome != RunStatus.InProgress;

        return new RecentResultResponse
        (
            facts.SearchId,
            facts.SearchName,
            facts.NightCount,
            facts.AdultCount,
            facts.ChildCount,
            facts.InfantCount,
            facts.IncludeFlights,
            skipped ? null : facts.SearchRunId,
            facts.RunStartedUtc,
            over && !skipped ? MinutesOf(facts) : null,
            StatusOf(facts),
            facts.DoneLookupCount,
            facts.LookupCount,
            facts.FailedLookupCount,
            facts.SkipReason ?? NoteOfFailure(facts),
            cheapestTotalAmount,
            over ? changeAmount : null,
            facts.DigestSentUtc
        );
    }



    /// <summary>
    /// How a search fared on a run.
    /// </summary>
    /// <param name="facts">The search on the run, as stored.</param>
    internal static RecentResultStatus StatusOf(SearchRunFacts facts)
    {
        if (facts.SkipReason is not null)
        {
            return RecentResultStatus.Skipped;
        }

        return facts.Outcome switch
        {
            RunStatus.InProgress => facts.DoneLookupCount == 0 ? RecentResultStatus.Queued : RecentResultStatus.InProgress,
            RunStatus.Complete => RecentResultStatus.Complete,
            RunStatus.Incomplete => RecentResultStatus.Incomplete,
            _ => RecentResultStatus.Failed,
        };
    }



    private static string? NoteOfFailure(SearchRunFacts facts)
    {
        return facts.Outcome == RunStatus.Failed && facts.AbortReason is not null
            ? FailedRunNotes.Of(facts.AbortKind)
            : null;
    }



    private static int? MinutesOf(SearchRunFacts facts)
    {
        return facts.LastCapturedUtc is { } last
            ? Math.Max(0, (int)Math.Ceiling((last - facts.RunStartedUtc).TotalMinutes))
            : null;
    }
}
