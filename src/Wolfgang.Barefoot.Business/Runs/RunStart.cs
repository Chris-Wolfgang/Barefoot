using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// The rules for starting a new run and for resuming the last one (ADR 0019).
/// </summary>
public static class RunStart
{
    /// <summary>
    /// What a request for a new run leads to. A new run always starts, unless a worker is working
    /// on the run before it at this moment (ADR 0019 §3 and §6).
    /// </summary>
    /// <param name="last">The run that was started last, or <see langword="null"/> when there is none.</param>
    /// <param name="now">The present instant.</param>
    public static RunStartDecision Decide(LastRun? last, DateTimeOffset now)
    {
        if (last is not { Status: RunStatus.InProgress } earlier)
        {
            return RunStartDecision.Start;
        }

        return IsLeaseLive(earlier.LatestLeaseExpiresUtc, now)
            ? RunStartDecision.Refuse
            : RunStartDecision.CloseEarlierAndStart;
    }



    /// <summary>
    /// Whether the last run can be resumed: it did not succeed (ADR 0019 §1, §2 and §4). There is no
    /// time limit (§7).
    /// </summary>
    /// <remarks>
    /// A run that is still <see cref="RunStatus.InProgress"/> counts as one that did not succeed (§4):
    /// its worker crashed and nothing closed it. This does not ask whether a worker is on that run
    /// at this moment. The caller asks <see cref="IsLeaseLive"/> for that, and refuses the resume
    /// while a lease is held.
    /// </remarks>
    /// <param name="lastStatus">
    /// Where the run that was started last stands, or <see langword="null"/> when there is no run.
    /// </param>
    public static bool CanResume(RunStatus? lastStatus)
    {
        return lastStatus is not null and not RunStatus.Complete;
    }



    /// <summary>
    /// Whether a lease is still held: it has an end, and that end has not come.
    /// </summary>
    /// <param name="leaseExpiresUtc">When the lease runs out, or <see langword="null"/> when nobody holds one.</param>
    /// <param name="now">The present instant.</param>
    public static bool IsLeaseLive(DateTimeOffset? leaseExpiresUtc, DateTimeOffset now)
    {
        return leaseExpiresUtc is { } end && now < end;
    }
}
