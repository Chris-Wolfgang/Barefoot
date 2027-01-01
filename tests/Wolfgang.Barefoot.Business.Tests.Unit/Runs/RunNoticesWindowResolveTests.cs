using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The run-start backstop for the issue that says a search's one-time window passed: a search that
/// runs again puts it right, should activating it with a window that has not passed not have
/// (DESIGN §12; Barefoot#114, Barefoot#938).
/// </summary>
public sealed class RunNoticesWindowResolveTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Mine = Id(100);

    private static readonly Guid Theirs = Id(102);

    private static readonly Guid Bay = Id(10);

    private static readonly Guid Gateway = Id(20);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunNoticeStore _store = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly RunNotices _notices;



    public RunNoticesWindowResolveTests()
    {
        _notices = new RunNotices(_store, _issues);
        _store.Hold(Mine, new SearchOwner(Pat, "Mine"));
        _store.Hold(Theirs, new SearchOwner(Kim, "Theirs"));
        _store.HoldResort(Bay, "Example Bay Resort");
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_passed_search_runs_again_with_a_new_window_puts_its_issue_right()
    {
        await TellAsync(Passed(Mine));

        await TellAsync(Upcoming(Mine, bayOnline: true));

        Assert.Empty(_issues.Open);
        Assert.Single(_issues.Raised);
    }



    [Fact]
    public async Task TellOwnersAsync_when_the_search_is_skipped_only_for_offline_resorts_still_puts_the_window_issue_right()
    {
        await TellAsync(Passed(Mine));

        await TellAsync(Upcoming(Mine, bayOnline: false));

        var open = Assert.Single(_issues.Open);
        Assert.Equal(IssueKind.ResortOffline, open.Kind);
    }



    [Fact]
    public async Task TellOwnersAsync_when_the_search_is_activated_with_its_window_still_passed_keeps_the_issue_open()
    {
        await TellAsync(Passed(Mine));

        await TellAsync(Passed(Mine));

        var open = Assert.Single(_issues.Open);
        Assert.Equal(IssueKind.WindowPassed, open.Kind);
        Assert.Equal(Mine, open.TargetId);
        Assert.Single(_issues.Raised);
    }



    [Fact]
    public async Task TellOwnersAsync_when_only_another_search_runs_leaves_the_window_issue_open()
    {
        await TellAsync(Passed(Mine));

        await TellAsync(Upcoming(Theirs, bayOnline: true));

        var open = Assert.Single(_issues.Open);
        Assert.Equal(IssueKind.WindowPassed, open.Kind);
        Assert.Equal(Mine, open.TargetId);
    }



    [Fact]
    public async Task TellOwnersAsync_when_the_new_window_passes_too_raises_the_issue_anew()
    {
        await TellAsync(Passed(Mine));
        await TellAsync(Upcoming(Mine, bayOnline: true));

        await TellAsync(Passed(Mine));

        Assert.Equal(Mine, Assert.Single(_issues.Open).TargetId);
        Assert.Equal(2, _issues.Raised.Count);
    }



    private Task TellAsync(params ActiveSearch[] searches)
    {
        var plan = RunPlanner.Plan(searches, Today, minimumLeadDays: 4);

        return _notices.TellOwnersAsync(searches, plan, Now, CancellationToken.None);
    }



    private static ActiveSearch Upcoming(Guid id, bool bayOnline)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [new ActiveSearchResort(Bay, Gateway, bayOnline)],
            Window = new OneTimeWindow(Today.AddDays(9), Today.AddDays(9)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static ActiveSearch Passed(Guid id)
    {
        return Upcoming(id, bayOnline: true) with { Window = new OneTimeWindow(Today.AddDays(-30), Today.AddDays(-20)) };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
