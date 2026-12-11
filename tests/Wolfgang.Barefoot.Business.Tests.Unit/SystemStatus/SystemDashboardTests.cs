using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Business.SystemStatus;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.SystemStatus;

/// <summary>The Admin's System dashboard (DESIGN §12; Barefoot#115).</summary>
public sealed class SystemDashboardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 30, 0, TimeSpan.FromHours(-5));

    private static readonly Guid RunId = Guid.Parse("60000000-0000-4000-8000-000000000001");

    private readonly InMemoryRunMonitorStore _runs = new();

    private readonly InMemorySystemStatusStore _store = new();

    private readonly SystemDashboard _dashboard;



    public SystemDashboardTests()
    {
        _dashboard = new SystemDashboard(new RunMonitorService(_runs), _runs, _store, TestClock.At(Now));
    }



    [Fact]
    public async Task GetAsync_when_there_is_a_past_run_and_a_worker_answers_them_with_the_counts_and_no_budget()
    {
        _runs.Hold(Run(RunStatus.Complete, abortReason: null));
        var seen = Now.AddHours(-12);
        _runs.LastWorker = new LastWorker("scraper-home", "1.2.0", seen);
        _store.Counts = new DashboardCounts
        (
            MonthSentDigestCount: 12,
            MonthFailedDigestCount: 0,
            UserCount: 5,
            ActiveUserCount: 3,
            ActiveSearchCount: 7,
            AirportsWithoutTimeZoneCount: 0
        );

        var dashboard = await _dashboard.GetAsync(CancellationToken.None);

        Assert.Equal(RunId, dashboard.LastRun!.Id);
        Assert.Equal(SystemDashboard.UnknownBudget, dashboard.Budget);
        Assert.Equal
        (
            (12, 0, "scraper-home", (DateTimeOffset?)seen, 5, 3, 7),
            (dashboard.MonthSentDigestCount, dashboard.MonthFailedDigestCount, dashboard.WorkerName, dashboard.WorkerLastSeenUtc, dashboard.UserCount, dashboard.ActiveUserCount, dashboard.ActiveSearchCount)
        );
        Assert.Empty(dashboard.NeedsAttention);
    }



    [Fact]
    public async Task GetAsync_when_called_counts_from_the_start_of_the_month_in_UTC()
    {
        await _dashboard.GetAsync(CancellationToken.None);

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), _store.LastMonthStartUtc);
    }



    [Fact]
    public async Task GetAsync_when_nothing_ran_and_no_worker_was_seen_answers_neither()
    {
        var dashboard = await _dashboard.GetAsync(CancellationToken.None);

        Assert.Null(dashboard.LastRun);
        Assert.Null(dashboard.WorkerName);
        Assert.Null(dashboard.WorkerLastSeenUtc);
    }



    [Fact]
    public void NeedsAttention_when_everything_is_wrong_lists_the_run_then_the_digests_then_the_airports()
    {
        var lastRun = RunMonitorService.HistoryOf(Run(RunStatus.Incomplete, "The breaker tripped."));

        var items = SystemDashboard.NeedsAttention(lastRun, Counts(failed: 2, withoutZone: 3));

        Assert.Equal
        (
            [
                new AttentionItemResponse("The last run did not finish", "The breaker tripped.", AttentionTarget.Runs),
                new AttentionItemResponse("Digests could not be delivered", "2 this month.", AttentionTarget.Deliveries),
                new AttentionItemResponse("Airports without a time zone", "3 airports have none yet.", AttentionTarget.ReferenceData),
            ],
            items
        );
    }



    [Theory]
    [InlineData(RunStatus.Failed, true)]
    [InlineData(RunStatus.Incomplete, true)]
    [InlineData(RunStatus.Complete, false)]
    public void NeedsAttention_when_the_last_run_ended_lists_it_only_when_it_did_not_finish(RunStatus status, bool listed)
    {
        var lastRun = RunMonitorService.HistoryOf(Run(status, abortReason: null));

        var items = SystemDashboard.NeedsAttention(lastRun, Counts(failed: 0, withoutZone: 0));

        Assert.Equal
        (
            listed ? [new AttentionItemResponse("The last run did not finish", $"It ended {status}.", AttentionTarget.Runs)] : [],
            items
        );
    }



    [Fact]
    public void NeedsAttention_when_there_was_no_run_and_nothing_is_wrong_lists_nothing()
    {
        Assert.Empty(SystemDashboard.NeedsAttention(null, Counts(failed: 0, withoutZone: 0)));
    }



    [Fact]
    public void Constructor_when_given_no_runs_workers_store_or_clock_throws()
    {
        var runs = new RunMonitorService(_runs);
        var clock = TestClock.At(Now);

        Assert.Throws<ArgumentNullException>("runs", () => new SystemDashboard(null!, _runs, _store, clock));
        Assert.Throws<ArgumentNullException>("workers", () => new SystemDashboard(runs, null!, _store, clock));
        Assert.Throws<ArgumentNullException>("store", () => new SystemDashboard(runs, _runs, null!, clock));
        Assert.Throws<ArgumentNullException>("clock", () => new SystemDashboard(runs, _runs, _store, null!));
    }



    private static DashboardCounts Counts(int failed, int withoutZone)
    {
        return new DashboardCounts
        (
            MonthSentDigestCount: 1,
            MonthFailedDigestCount: failed,
            UserCount: 1,
            ActiveUserCount: 1,
            ActiveSearchCount: 1,
            AirportsWithoutTimeZoneCount: withoutZone
        );
    }



    private static PastRun Run(RunStatus status, string? abortReason)
    {
        return new PastRun
        (
            RunId,
            "schedule",
            status,
            Now.AddHours(-13),
            ResumedUtc: null,
            Now.AddHours(-12),
            WorkedSecondsBeforeResume: 0,
            abortReason,
            new WorkProgress(3, 4, 1),
            new WorkProgress(1, 2, 0),
            SentDigestCount: 5,
            FailedDigestCount: 1
        );
    }
}
