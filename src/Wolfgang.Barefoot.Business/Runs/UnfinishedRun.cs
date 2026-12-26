using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// How a run that was left unfinished ends when it will not be worked on again, as when a newer run
/// starts (ADR 0019 §6).
/// </summary>
/// <remarks>
/// The run is <see cref="RunStatus.Failed"/>: it can no longer be resumed, though it keeps the
/// results it has. Each search gets the outcome its work earned (<see cref="RunOutcome"/>), and the
/// run ends at its last claim, so the time it stood idle is not counted as work.
/// </remarks>
public static class UnfinishedRun
{
    /// <summary>
    /// The ending of an unfinished run.
    /// </summary>
    /// <param name="run">Where the run stands.</param>
    /// <param name="work">Where its work stands.</param>
    /// <param name="closedUtc">When it is closed: its end when no work of it was ever claimed.</param>
    /// <returns>The ending, for the store to write.</returns>
    /// <exception cref="ArgumentOutOfRangeException">A lookup has a status no row is stored with.</exception>
    public static RunClosure ClosureOf
    (
        RunState run,
        RunWork work,
        DateTimeOffset closedUtc
    )
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(work);

        return new RunClosure
        {
            RunId = run.Id,
            Status = RunStatus.Failed,
            FinishedUtc = run.LastClaimUtc ?? closedUtc,
            Outcomes = RunOutcome.ForEverySearch(work),
        };
    }
}
