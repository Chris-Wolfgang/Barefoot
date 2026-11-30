using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// Everything a new run is created from (<see cref="RunPlanner"/>).
/// </summary>
/// <param name="Searches">The searches the run covers, the one that runs first at the front.</param>
/// <param name="Skipped">The active searches the run leaves out, and why.</param>
/// <param name="Expansion">The whole work list of the covered searches.</param>
public sealed record RunPlan
(
    IReadOnlyList<PlannedSearch> Searches,
    IReadOnlyList<SkippedSearch> Skipped,
    Expansion Expansion
);
