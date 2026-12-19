using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Entities;

/// <summary>
/// One search's part in one run (DESIGN §8): the check-in window as it resolved on the day, how far
/// the search has come, and how it ended.
/// </summary>
[NotAudited]
public sealed class MatrixRun
{
    /// <summary>The row's key.</summary>
    public required Guid Id { get; set; }



    /// <summary>The <see cref="Run"/> this is part of.</summary>
    public required Guid RunId { get; set; }



    /// <summary>The <see cref="SearchMatrix"/> that was run.</summary>
    public required Guid SearchMatrixId { get; set; }



    /// <summary>The first check-in the search's window resolved to when the run started.</summary>
    public required DateOnly FirstCheckIn { get; set; }



    /// <summary>The last check-in the search's window resolved to when the run started.</summary>
    public required DateOnly LastCheckIn { get; set; }



    /// <summary>How far the search has come within the run.</summary>
    public required SearchRunStage Stage { get; set; }



    /// <summary>How the run went for this search. It is in progress until the run is finished.</summary>
    public RunStatus Outcome { get; set; }



    /// <summary>
    /// Why the run left the search out, for example because its window had passed, or
    /// <see langword="null"/> when the search was run. A skipped search has no lookups.
    /// </summary>
    public string? SkipReason { get; set; }



    /// <summary>
    /// The cheapest total among the rooms the run found for the search that pass its digest
    /// filters, as it was when the search was completed for the run; <see langword="null"/> when
    /// none passed or the totals were not stored (<see cref="TotalsSearchVersion"/>).
    /// </summary>
    public decimal? CheapestTotalAmount { get; set; }



    /// <summary>
    /// How much <see cref="CheapestTotalAmount"/> changed against the run before, as it was when the
    /// search was completed for the run; <see langword="null"/> when either run had no cheapest total
    /// or the totals were not stored.
    /// </summary>
    public decimal? ChangeAmount { get; set; }



    /// <summary>
    /// The search's <c>Version</c> the stored totals were worked out under, or
    /// <see langword="null"/> when no totals are stored. While the search still has this version its
    /// digest filters are the ones the totals were worked out with (Barefoot#828).
    /// </summary>
    public long? TotalsSearchVersion { get; set; }
}
