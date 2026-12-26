using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A new start closes a run that was left in progress in the same save: as failed, each search with
/// the outcome its work earned, every lease given back, ending at its last claim (ADR 0019 §6;
/// Barefoot#890).
/// </summary>
public sealed class RunStarterClosesEarlierRunTests
{
    private const int LeaseSeconds = 120;

    private static readonly Guid Earlier = new(200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Mine = new(100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Theirs = new(101, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Request = new(300, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateTimeOffset Now = new(2027, 3, 2, 2, 0, 0, TimeSpan.Zero);

    private static readonly StartRunRequest Scheduled = new("schedule");

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly RunStarter _starter;



    public RunStarterClosesEarlierRunTests()
    {
        _settings.Set(RunSettings.LeaseSeconds, LeaseSeconds);
        _starter = new RunStarter
        (
            _store,
            _settings,
            TestClock.At(Now),
            new RunNotices(new InMemoryRunNoticeStore(), new InMemoryIssueStore())
        );
    }



    [Fact]
    public async Task StartAsync_when_the_earlier_run_crashed_part_way_closes_it_as_failed_with_the_outcome_of_each_search()
    {
        var lastClaim = Now.AddHours(-23).AddMinutes(-50);
        HoldCrashedRun(lastClaim);

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        var closure = Assert.Single(_store.Closures);
        Assert.Same(closure, Assert.Single(_store.Created).EarlierRunClosure);
        Assert.Equal(Earlier, closure.RunId);
        Assert.Equal(RunStatus.Failed, closure.Status);
        Assert.Equal(lastClaim, closure.FinishedUtc);
        Assert.Equal(RunStatus.Complete, closure.Outcomes[Mine]);
        Assert.Equal(RunStatus.Incomplete, closure.Outcomes[Theirs]);
        Assert.Equal(RunStatus.Failed, await _store.ReadStatusAsync(Earlier, CancellationToken.None));
    }



    [Fact]
    public async Task StartAsync_when_the_earlier_run_crashed_holding_a_lease_that_ran_out_gives_the_lease_back()
    {
        HoldCrashedRun(Now.AddHours(-1));
        _store.SetLookupAttempt(Earlier, Request, new WorkAttempt(Guid.NewGuid(), Now.AddMinutes(-55), ResultSha256: null));

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        var attempt = await _store.ReadLookupAttemptAsync(Earlier, Request, CancellationToken.None);
        Assert.Null(attempt!.LeaseExpiresUtc);
    }



    [Fact]
    public async Task StartAsync_when_the_earlier_run_never_had_work_claimed_ends_it_when_the_new_run_starts()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Equal(Now, Assert.Single(_store.Closures).FinishedUtc);
    }



    [Fact]
    public async Task StartAsync_when_the_earlier_run_is_finished_closes_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.Incomplete, LatestLeaseExpiresUtc: null, Now.AddDays(-1)));

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Null(Assert.Single(_store.Created).EarlierRunClosure);
        Assert.Empty(_store.Closures);
    }



    /// <summary>
    /// A run left in progress in which Mine got its one lookup done and Theirs got one of two.
    /// </summary>
    private void HoldCrashedRun(DateTimeOffset lastClaimUtc)
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, lastClaimUtc));
        _store.SetWork
        (
            Earlier,
            new RunWork
            (
                [Mine, Theirs],
                [],
                [WorkStatus.Succeeded, WorkStatus.Pending],
                [
                    new SearchWork(Mine, WorkStatus.Succeeded),
                    new SearchWork(Theirs, WorkStatus.Succeeded),
                    new SearchWork(Theirs, WorkStatus.Pending),
                ]
            )
        );
    }
}
