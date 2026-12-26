using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A run left unfinished that will not be worked on again ends as failed, each search with the
/// outcome its work earned, at its last claim (ADR 0019 §6; Barefoot#890).
/// </summary>
public sealed class UnfinishedRunTests
{
    private static readonly Guid RunId = new(200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Mine = new(100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Theirs = new(101, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Untouched = new(102, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Skipped = new(103, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateTimeOffset Closed = new(2027, 3, 2, 2, 0, 0, TimeSpan.Zero);

    private static readonly RunWork Work = new
    (
        [Mine, Theirs, Untouched],
        [Skipped],
        [WorkStatus.Succeeded, WorkStatus.Pending, WorkStatus.Failed],
        [
            new SearchWork(Mine, WorkStatus.Succeeded),
            new SearchWork(Theirs, WorkStatus.Succeeded),
            new SearchWork(Theirs, WorkStatus.Pending),
            new SearchWork(Untouched, WorkStatus.Failed),
        ]
    );



    [Fact]
    public void ClosureOf_when_the_run_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("run", () => UnfinishedRun.ClosureOf(null!, Work, Closed));
    }



    [Fact]
    public void ClosureOf_when_the_work_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("work", () => UnfinishedRun.ClosureOf(Run(lastClaimUtc: null), null!, Closed));
    }



    [Fact]
    public void ClosureOf_when_work_was_claimed_ends_the_run_as_failed_at_its_last_claim()
    {
        var lastClaim = Closed.AddHours(-23).AddMinutes(-50);

        var closure = UnfinishedRun.ClosureOf(Run(lastClaim), Work, Closed);

        Assert.Equal(RunId, closure.RunId);
        Assert.Equal(RunStatus.Failed, closure.Status);
        Assert.Equal(lastClaim, closure.FinishedUtc);
        Assert.Null(closure.AbortReason);
        Assert.Null(closure.AbortKind);
    }



    [Fact]
    public void ClosureOf_when_no_work_was_ever_claimed_ends_the_run_when_it_is_closed()
    {
        var closure = UnfinishedRun.ClosureOf(Run(lastClaimUtc: null), Work, Closed);

        Assert.Equal(Closed, closure.FinishedUtc);
    }



    [Fact]
    public void ClosureOf_when_the_searches_got_different_amounts_done_gives_each_the_outcome_it_earned()
    {
        var closure = UnfinishedRun.ClosureOf(Run(Closed.AddHours(-1)), Work, Closed);

        Assert.Equal
        (
            new Dictionary<Guid, RunStatus>
            {
                [Mine] = RunStatus.Complete,
                [Theirs] = RunStatus.Incomplete,
                [Untouched] = RunStatus.Failed,
                [Skipped] = RunStatus.Failed,
            },
            closure.Outcomes
        );
    }



    [Fact]
    public void ForEverySearch_when_the_work_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("work", () => RunOutcome.ForEverySearch(null!));
    }



    private static RunState Run(DateTimeOffset? lastClaimUtc)
    {
        return new RunState(RunId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, lastClaimUtc);
    }
}
