using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// The rules for starting a new run and for resuming the last one (ADR 0019).
/// </summary>
public static class RunStart
{
    /// <summary>
    /// What a request for a new run leads to. A new run always starts, unless a worker is working
    /// on the run before it at this moment (ADR 0019 §3 and §6; ADR 0020).
    /// </summary>
    /// <param name="last">The run that was started last, or <see langword="null"/> when there is none.</param>
    /// <param name="now">The present instant.</param>
    /// <param name="leaseLength">
    /// How long a lease lasts (<c>run.lease_seconds</c>): a run claimed less than this long ago
    /// still has a worker. It is required, so no caller can turn the recent-claim rule off by
    /// leaving it out; <see cref="TimeSpan.Zero"/> makes the window empty.
    /// </param>
    public static RunStartDecision Decide(LastRun? last, DateTimeOffset now, TimeSpan leaseLength)
    {
        if (last is not { Status: RunStatus.InProgress } earlier)
        {
            return RunStartDecision.Start;
        }

        return HasWorker(earlier, now, leaseLength)
            ? RunStartDecision.Refuse
            : RunStartDecision.CloseEarlierAndStart;
    }



    /// <summary>
    /// Whether a worker is on the run at this moment: it holds a lease that has not run out, or it
    /// claimed work less than one lease length ago (ADR 0019 §6; ADR 0020). Storing a result gives
    /// the lease back, so between a result and the next claim only the claim tells.
    /// </summary>
    /// <param name="last">The run.</param>
    /// <param name="now">The present instant.</param>
    /// <param name="leaseLength">How long a lease lasts (<c>run.lease_seconds</c>).</param>
    public static bool HasWorker(LastRun last, DateTimeOffset now, TimeSpan leaseLength)
    {
        return IsLeaseLive(last.LatestLeaseExpiresUtc, now)
            || (last.LastClaimUtc is { } claimed && IsLeaseLive(claimed + leaseLength, now));
    }



    /// <summary>
    /// Whether the last run can be resumed: it did not succeed (ADR 0019 §1, §2 and §4). There is no
    /// time limit (§7).
    /// </summary>
    /// <remarks>
    /// A run that is still <see cref="RunStatus.InProgress"/> counts as one that did not succeed (§4):
    /// its worker crashed and nothing closed it. This does not ask whether a worker is on that run
    /// at this moment. The caller asks <see cref="HasWorker"/> for that, and refuses the resume
    /// while one is.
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
