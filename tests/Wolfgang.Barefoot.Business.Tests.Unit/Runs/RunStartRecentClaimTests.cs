using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A run claimed less than one lease length ago still has a worker, though it holds no lease
/// (ADR 0019 §6; ADR 0020).
/// </summary>
public sealed class RunStartRecentClaimTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 6, 40, 0, TimeSpan.Zero);

    private static readonly TimeSpan LeaseLength = TimeSpan.FromSeconds(300);



    [Fact]
    public void HasWorker_when_the_run_holds_a_live_lease_and_was_never_claimed_is_true()
    {
        Assert.True(RunStart.HasWorker(new LastRun(RunStatus.InProgress, Now.AddTicks(1)), Now, LeaseLength));
    }



    [Fact]
    public void HasWorker_when_the_run_holds_no_lease_and_was_never_claimed_is_false()
    {
        Assert.False(RunStart.HasWorker(new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null), Now, LeaseLength));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-299)]
    public void HasWorker_when_the_last_claim_is_within_one_lease_length_is_true(int secondsFromNow)
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(secondsFromNow));

        Assert.True(RunStart.HasWorker(last, Now, LeaseLength));
    }



    [Fact]
    public void HasWorker_when_the_last_claim_is_one_tick_short_of_a_lease_length_ago_is_true()
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now - LeaseLength + TimeSpan.FromTicks(1));

        Assert.True(RunStart.HasWorker(last, Now, LeaseLength));
    }



    [Theory]
    [InlineData(-300)]
    [InlineData(-301)]
    public void HasWorker_when_one_lease_length_has_passed_since_the_last_claim_is_false(int secondsFromNow)
    {
        var last = new LastRun(RunStatus.InProgress, Now.AddSeconds(-1), Now.AddSeconds(secondsFromNow));

        Assert.False(RunStart.HasWorker(last, Now, LeaseLength));
    }



    [Fact]
    public void Decide_when_the_run_in_progress_was_claimed_within_one_lease_length_refuses()
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(-10));

        Assert.Equal(RunStartDecision.Refuse, RunStart.Decide(last, Now, LeaseLength));
    }



    [Fact]
    public void Decide_when_one_lease_length_has_passed_since_the_claim_closes_the_earlier_run()
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now - LeaseLength);

        Assert.Equal(RunStartDecision.CloseEarlierAndStart, RunStart.Decide(last, Now, LeaseLength));
    }



    [Fact]
    public void Decide_when_no_lease_length_is_given_counts_only_a_live_lease()
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(-1));

        Assert.Equal(RunStartDecision.CloseEarlierAndStart, RunStart.Decide(last, Now));
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public void Decide_when_a_finished_run_was_claimed_just_now_starts(RunStatus status)
    {
        Assert.Equal(RunStartDecision.Start, RunStart.Decide(new LastRun(status, LatestLeaseExpiresUtc: null, Now), Now, LeaseLength));
    }
}
