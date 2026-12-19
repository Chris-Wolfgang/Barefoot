using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// Between a stored result and the next claim a run holds no lease. Starting or resuming a run
/// still leaves it to its worker while its last claim is less than one lease length
/// (<c>run.lease_seconds</c>) ago (ADR 0019 §6; ADR 0020; Barefoot#424).
/// </summary>
public sealed class RunStarterRecentClaimTests
{
    private const int LeaseSeconds = 120;

    private static readonly Guid Earlier = new(200, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid Mine = new(100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private static readonly StartRunRequest Scheduled = new("schedule");

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly RunStarter _starter;



    public RunStarterRecentClaimTests()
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
    public async Task StartAsync_when_a_result_was_stored_within_one_lease_length_of_the_claim_is_refused_and_closes_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(1 - LeaseSeconds)));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _starter.StartAsync(Scheduled, CancellationToken.None));

        Assert.Same(RunErrors.InProgress, exception.Code);
        Assert.Empty(_store.Created);
        Assert.Equal(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(1 - LeaseSeconds)), _store.LastRun);
    }



    [Theory]
    [InlineData(LeaseSeconds)]
    [InlineData(LeaseSeconds + 60)]
    public async Task StartAsync_when_one_lease_length_has_passed_since_the_claim_closes_the_earlier_run(int secondsAgo)
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(-secondsAgo)));

        var response = await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Equal(Earlier, Assert.Single(_store.Created).EarlierRunToClose);
        Assert.NotEqual(Earlier, response.Id);
    }



    [Fact]
    public async Task ResumeAsync_when_the_run_was_claimed_within_one_lease_length_is_refused_and_requeues_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(1 - LeaseSeconds)));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _starter.ResumeAsync(CancellationToken.None));

        Assert.Same(RunErrors.InProgress, exception.Code);
        Assert.Empty(_store.Reopened);
    }



    [Theory]
    [InlineData(LeaseSeconds)]
    [InlineData(LeaseSeconds + 60)]
    public async Task ResumeAsync_when_one_lease_length_has_passed_since_the_claim_resumes_the_run(int secondsAgo)
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now.AddSeconds(-secondsAgo)));
        _store.SetWork(Earlier, new RunWork([Mine], [], [], []));

        var response = await _starter.ResumeAsync(CancellationToken.None);

        Assert.Equal(Earlier, response!.Id);
        Assert.Equal((Earlier, Now), Assert.Single(_store.Reopened));
    }



    [Fact]
    public async Task ResumeAsync_when_a_failed_run_was_claimed_just_now_resumes_it()
    {
        _store.Hold(new RunState(Earlier, RunStatus.Failed, LatestLeaseExpiresUtc: null, Now));
        _store.SetWork(Earlier, new RunWork([Mine], [], [], []));

        var response = await _starter.ResumeAsync(CancellationToken.None);

        Assert.Equal(Earlier, response!.Id);
        Assert.Equal((Earlier, Now), Assert.Single(_store.Reopened));
    }
}
