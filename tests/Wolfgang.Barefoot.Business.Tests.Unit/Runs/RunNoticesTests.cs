using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A run takes a search whose one-time window has passed out of the runs and tells its owner, and
/// tells the owner of a search with an offline resort that the resort is skipped (DESIGN §4).
/// </summary>
public sealed class RunNoticesTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Mine = Id(100);

    private static readonly Guid AlsoMine = Id(101);

    private static readonly Guid Theirs = Id(102);

    private static readonly Guid Passed = Id(103);

    private static readonly Guid Bay = Id(10);

    private static readonly Guid Cove = Id(11);

    private static readonly Guid Gateway = Id(20);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateOnly March10 = new(2027, 3, 10);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunNoticeStore _store = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly RunNotices _notices;



    public RunNoticesTests()
    {
        _notices = new RunNotices(_store, _issues);
        _store.Hold(Mine, new SearchOwner(Pat, "Mine"));
        _store.Hold(AlsoMine, new SearchOwner(Pat, "Also mine"));
        _store.Hold(Theirs, new SearchOwner(Kim, "Theirs"));
        _store.Hold(Passed, new SearchOwner(Pat, "Last autumn"));
        _store.HoldResort(Bay, "Example Bay Resort");
        _store.HoldResort(Cove, "Example Cove Resort");
    }



    [Fact]
    public async Task TellOwnersAsync_when_every_search_runs_in_full_raises_nothing_and_deactivates_nothing()
    {
        await TellAsync(Search(Mine, bayOnline: true), Search(Theirs, bayOnline: true));

        Assert.Empty(_issues.Raised);
        Assert.Empty(_store.Deactivated);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_resort_is_listed_again_puts_its_issue_right_and_leaves_the_others()
    {
        await TellAsync(Search(Mine, bayOnline: false) with { Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: false), new ActiveSearchResort(Cove, Gateway, IsOnline: false)] });

        await TellAsync(Search(Mine, bayOnline: true) with { Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: true), new ActiveSearchResort(Cove, Gateway, IsOnline: false)] });

        var open = Assert.Single(_issues.Open);
        Assert.Equal(IssueKind.ResortOffline, open.Kind);
        Assert.Equal(Cove, open.TargetId);
        Assert.Equal(2, _issues.Raised.Count);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_resort_no_search_includes_any_more_is_online_again_puts_its_issue_right()
    {
        await TellAsync(Search(Mine, bayOnline: false));
        _store.HoldBackOnline(Bay);

        await TellAsync();

        Assert.Empty(_issues.Open);
        Assert.Single(_issues.Raised);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_resort_goes_offline_again_after_being_listed_raises_its_issue_anew()
    {
        await TellAsync(Search(Mine, bayOnline: false));
        await TellAsync(Search(Mine, bayOnline: true));

        await TellAsync(Search(Mine, bayOnline: false));

        Assert.Equal(Bay, Assert.Single(_issues.Open).TargetId);
        Assert.Equal(2, _issues.Raised.Count);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_one_time_window_has_passed_tells_the_owner_and_deactivates_the_search()
    {
        await TellAsync(Search(Mine, bayOnline: true), PassedSearch());

        var issue = Assert.Single(_issues.Raised);
        Assert.Equal(Pat, issue.UserId);
        Assert.Equal(IssueKind.WindowPassed, issue.Kind);
        Assert.Equal(Passed, issue.TargetId);
        Assert.Contains("\"Last autumn\"", issue.Subject, StringComparison.Ordinal);
        Assert.Equal(Now, issue.RaisedUtc);
        Assert.Equal([Passed], _store.Deactivated);
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_resort_is_offline_tells_each_owner_once_however_many_searches_have_it()
    {
        await TellAsync(Search(Mine, bayOnline: false), Search(AlsoMine, bayOnline: false), Search(Theirs, bayOnline: false));

        Assert.Equal(2, _issues.Raised.Count);
        Assert.All
        (
            _issues.Raised,
            issue =>
            {
                Assert.Equal(IssueKind.ResortOffline, issue.Kind);
                Assert.Equal(Bay, issue.TargetId);
                Assert.StartsWith("Example Bay Resort is offline", issue.Subject, StringComparison.Ordinal);
                Assert.Equal(Now, issue.RaisedUtc);
            }
        );
        Assert.Equal([Pat, Kim], _issues.Raised.Select(issue => issue.UserId));
        Assert.Empty(_store.Deactivated);
    }



    [Fact]
    public async Task TellOwnersAsync_when_every_resort_of_a_search_is_offline_tells_the_owner_about_each()
    {
        var search = Search(Mine, bayOnline: false) with
        {
            Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: false), new ActiveSearchResort(Cove, Gateway, IsOnline: false)],
        };

        await TellAsync(search);

        Assert.Equal([Bay, Cove], _issues.Raised.Select(issue => issue.TargetId));
    }



    [Fact]
    public async Task TellOwnersAsync_when_a_passed_search_has_an_offline_resort_tells_only_about_the_window()
    {
        await TellAsync(PassedSearch() with { Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: false)] });

        Assert.Equal(IssueKind.WindowPassed, Assert.Single(_issues.Raised).Kind);
    }



    [Fact]
    public async Task TellOwnersAsync_when_called_on_the_next_run_raises_no_issue_a_second_time()
    {
        await TellAsync(Search(Mine, bayOnline: false));
        await TellAsync(Search(Mine, bayOnline: false));

        Assert.Single(_issues.Raised);
    }



    [Fact]
    public async Task TellOwnersAsync_when_the_search_or_the_resort_is_no_longer_known_raises_nothing_for_it()
    {
        var unknownSearch = Search(Id(900), bayOnline: false);
        var unknownResort = Search(Mine, bayOnline: true) with { Resorts = [new ActiveSearchResort(Id(901), Gateway, IsOnline: false)] };
        var unknownPassed = PassedSearch() with { SearchId = Id(902) };

        await TellAsync(unknownSearch, unknownResort, unknownPassed);

        Assert.Empty(_issues.Raised);
        Assert.Empty(_store.Deactivated);
    }



    [Fact]
    public async Task TellOwnersAsync_when_an_argument_is_null_throws()
    {
        var plan = RunPlanner.Plan([], Today, minimumLeadDays: 4);

        await Assert.ThrowsAsync<ArgumentNullException>("searches", () => _notices.TellOwnersAsync(null!, plan, Now, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("plan", () => _notices.TellOwnersAsync([], null!, Now, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new RunNotices(null!, _issues));
        Assert.Throws<ArgumentNullException>("issues", () => new RunNotices(_store, null!));
    }



    private Task TellAsync(params ActiveSearch[] searches)
    {
        var plan = RunPlanner.Plan(searches, Today, minimumLeadDays: 4);

        return _notices.TellOwnersAsync(searches, plan, Now, CancellationToken.None);
    }



    private static ActiveSearch Search(Guid id, bool bayOnline)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [new ActiveSearchResort(Bay, Gateway, bayOnline), new ActiveSearchResort(Cove, Gateway, IsOnline: true)],
            Window = new OneTimeWindow(March10, March10),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static ActiveSearch PassedSearch()
    {
        return Search(Passed, bayOnline: true) with { Window = new OneTimeWindow(Today.AddDays(-30), Today.AddDays(-20)) };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
