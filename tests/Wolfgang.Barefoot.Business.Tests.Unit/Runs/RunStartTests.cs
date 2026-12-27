using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A new run always starts unless a worker is on the earlier one; only a run that did not succeed
/// is resumed (ADR 0019).
/// </summary>
public sealed class RunStartTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public void Decide_when_there_is_no_earlier_run_starts()
    {
        Assert.Equal(RunStartDecision.Start, RunStart.Decide(last: null, Now, TimeSpan.Zero));
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public void Decide_when_the_earlier_run_is_finished_starts(RunStatus status)
    {
        Assert.Equal(RunStartDecision.Start, RunStart.Decide(new LastRun(status, LatestLeaseExpiresUtc: null, LastClaimUtc: null), Now, TimeSpan.Zero));
    }



    [Fact]
    public void Decide_when_the_earlier_run_is_finished_ignores_a_lease_it_still_carries()
    {
        var last = new LastRun(RunStatus.Incomplete, Now.AddMinutes(5), LastClaimUtc: null);

        Assert.Equal(RunStartDecision.Start, RunStart.Decide(last, Now, TimeSpan.Zero));
    }



    [Fact]
    public void Decide_when_the_earlier_run_is_in_progress_and_holds_no_lease_closes_it_and_starts()
    {
        var last = new LastRun(RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null);

        Assert.Equal(RunStartDecision.CloseEarlierAndStart, RunStart.Decide(last, Now, TimeSpan.Zero));
    }



    [Fact]
    public void Decide_when_the_earlier_run_is_in_progress_and_its_lease_expired_closes_it_and_starts()
    {
        Assert.Equal
        (
            RunStartDecision.CloseEarlierAndStart,
            RunStart.Decide(new LastRun(RunStatus.InProgress, Now.AddTicks(-1), LastClaimUtc: null), Now, TimeSpan.Zero)
        );
        Assert.Equal
        (
            RunStartDecision.CloseEarlierAndStart,
            RunStart.Decide(new LastRun(RunStatus.InProgress, Now, LastClaimUtc: null), Now, TimeSpan.Zero)
        );
    }



    [Fact]
    public void Decide_when_a_worker_holds_a_lease_on_the_earlier_run_refuses()
    {
        Assert.Equal
        (
            RunStartDecision.Refuse,
            RunStart.Decide(new LastRun(RunStatus.InProgress, Now.AddTicks(1), LastClaimUtc: null), Now, TimeSpan.Zero)
        );
    }



    [Theory]
    [InlineData(RunStatus.InProgress, true)]
    [InlineData(RunStatus.Incomplete, true)]
    [InlineData(RunStatus.Failed, true)]
    [InlineData(RunStatus.Complete, false)]
    public void CanResume_when_the_last_run_did_not_succeed_is_true(RunStatus status, bool expected)
    {
        Assert.Equal(expected, RunStart.CanResume(status));
    }



    [Fact]
    public void CanResume_when_there_is_no_run_is_false()
    {
        Assert.False(RunStart.CanResume(lastStatus: null));
    }



    [Fact]
    public void IsLeaseLive_when_the_end_has_not_come_is_true()
    {
        Assert.True(RunStart.IsLeaseLive(Now.AddTicks(1), Now));
        Assert.True(RunStart.IsLeaseLive(Now.AddMinutes(5), Now));
    }



    [Fact]
    public void IsLeaseLive_when_the_end_has_come_or_nobody_holds_one_is_false()
    {
        Assert.False(RunStart.IsLeaseLive(Now, Now));
        Assert.False(RunStart.IsLeaseLive(Now.AddTicks(-1), Now));
        Assert.False(RunStart.IsLeaseLive(leaseExpiresUtc: null, Now));
    }



    [Fact]
    public void IsLeaseLive_when_the_end_is_in_another_offset_compares_the_instants()
    {
        var end = new DateTimeOffset(2026, 11, 4, 1, 45, 0, TimeSpan.FromHours(-5));

        Assert.True(RunStart.IsLeaseLive(end, Now));
    }
}
