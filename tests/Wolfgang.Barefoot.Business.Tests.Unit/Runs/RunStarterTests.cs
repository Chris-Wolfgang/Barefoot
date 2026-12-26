using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// Starting a run creates it with its whole work list, closes a run that was left in progress, and
/// is refused only while a worker is on the earlier run (DESIGN §5; ADR 0019).
/// </summary>
public sealed class RunStarterTests
{
    private static readonly Guid Mine = Id(100);

    private static readonly Guid Theirs = Id(101);

    private static readonly Guid Passed = Id(102);

    private static readonly Guid Offline = Id(103);

    private static readonly Guid Bay = Id(1);

    private static readonly Guid Gateway = Id(10);

    private static readonly Guid Earlier = Id(200);

    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateOnly March10 = new(2027, 3, 10);

    private static readonly StartRunRequest Scheduled = new("schedule");

    private readonly InMemoryRunStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly InMemoryRunNoticeStore _names = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly RunNotices _notices;

    private readonly RunStarter _starter;



    public RunStarterTests()
    {
        _notices = new RunNotices(_names, _issues);
        _starter = new RunStarter(_store, _settings, TestClock.At(Now), _notices);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        var clock = TestClock.Create();

        Assert.Throws<ArgumentNullException>("store", () => new RunStarter(null!, _settings, clock, _notices));
        Assert.Throws<ArgumentNullException>("settings", () => new RunStarter(_store, null!, clock, _notices));
        Assert.Throws<ArgumentNullException>("clock", () => new RunStarter(_store, _settings, null!, _notices));
        Assert.Throws<ArgumentNullException>("notices", () => new RunStarter(_store, _settings, clock, null!));
    }



    [Fact]
    public async Task StartAsync_when_the_trigger_is_longer_than_is_stored_cuts_it()
    {
        _store.Hold(Search(Mine));

        await _starter.StartAsync(new StartRunRequest(new string('t', RunText.MaxNameLength + 1)), CancellationToken.None);

        Assert.Equal(new string('t', 200), Assert.Single(_store.Created).Trigger);
    }



    [Fact]
    public async Task StartAsync_when_there_is_no_earlier_run_creates_a_run_in_progress()
    {
        _store.Hold(Search(Mine));

        var response = await _starter.StartAsync(new StartRunRequest("  schedule "), CancellationToken.None);

        var created = Assert.Single(_store.Created);
        Assert.Equal("schedule", created.Trigger);
        Assert.Equal(Now, created.StartedUtc);
        Assert.Null(created.EarlierRunToClose);
        Assert.Equal(_store.LastRun!.Id, response.Id);
        Assert.Equal(RunStatus.InProgress, response.Status);
        Assert.Equal([Mine], response.SearchIds);
    }



    [Fact]
    public async Task StartAsync_when_searches_can_run_gives_the_store_their_windows_and_the_shared_work_list()
    {
        _store.Hold(Search(Mine));
        _store.Hold(Search(Theirs) with { RunOrder = 75 });

        var response = await _starter.StartAsync(Scheduled, CancellationToken.None);

        var created = Assert.Single(_store.Created);
        Assert.Equal
        (
            [
                new NewRunSearch(Theirs, March10, March10, SkipReason: null),
                new NewRunSearch(Mine, March10, March10, SkipReason: null),
            ],
            created.Searches
        );
        Assert.Single(created.Expansion.Requests);
        Assert.Equal([Theirs, Mine], created.Expansion.Items.Select(item => item.SearchId));
        Assert.Equal([Theirs, Mine], response.SearchIds);
    }



    [Fact]
    public async Task StartAsync_when_a_search_is_left_out_stores_it_with_its_reason_and_does_not_answer_with_it()
    {
        _store.Hold(Search(Passed) with { Window = new OneTimeWindow(Today.AddDays(-9), Today.AddDays(3)) });
        _store.Hold(Search(Offline) with { Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: false)] });
        _store.Hold(Search(Mine));

        var response = await _starter.StartAsync(Scheduled, CancellationToken.None);

        var created = Assert.Single(_store.Created);
        Assert.Equal
        (
            [
                new NewRunSearch(Mine, March10, March10, SkipReason: null),
                new NewRunSearch(Passed, Today.AddDays(-9), Today.AddDays(3), "The check-in window has passed."),
                new NewRunSearch(Offline, March10, March10, "The booking site lists none of its resorts."),
            ],
            created.Searches
        );
        Assert.Equal([Mine], response.SearchIds);
        Assert.Equal("The check-in window has passed.", RunStarter.WindowPassedReason);
        Assert.Equal("The booking site lists none of its resorts.", RunStarter.NoResortOnlineReason);
    }



    [Fact]
    public async Task StartAsync_when_the_lead_time_is_set_resolves_the_windows_with_it_on_the_utc_day()
    {
        _settings.Set(RunSettings.MinLeadDays, 10);
        _store.Hold(Search(Mine) with { Window = new OneTimeWindow(March10, March10.AddDays(5)) });

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        // The first of March in UTC, although it is already the second further east: 1 + 10 days.
        var search = Assert.Single(Assert.Single(_store.Created).Searches);
        Assert.Equal(new DateOnly(2027, 3, 11), search.FirstCheckIn);
        Assert.Equal(March10.AddDays(5), search.LastCheckIn);
    }



    [Fact]
    public async Task StartAsync_when_the_clock_is_in_another_offset_takes_the_day_in_utc()
    {
        var east = new DateTimeOffset(2027, 3, 2, 4, 30, 0, TimeSpan.FromHours(5));
        var starter = new RunStarter(_store, _settings, TestClock.At(east), _notices);
        _store.Hold(Search(Mine) with { Window = new OneTimeWindow(Today, Today.AddDays(4)) });

        await starter.StartAsync(Scheduled, CancellationToken.None);

        var search = Assert.Single(Assert.Single(_store.Created).Searches);
        Assert.Equal(Today.AddDays(4), search.FirstCheckIn);
        Assert.Null(search.SkipReason);
    }



    [Fact]
    public async Task StartAsync_when_answering_hands_the_worker_its_politeness_values()
    {
        var byDefault = await _starter.StartAsync(Scheduled, CancellationToken.None);
        _settings.Set(RunSettings.PolitenessDelayMs, 4000);
        _settings.Set(RunSettings.PolitenessJitterMs, 100);
        _store.Hold(new RunState(byDefault.Id, RunStatus.Complete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        var changed = await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Equal(new WorkerSettings(2500, 750), byDefault.Worker);
        Assert.Equal(new WorkerSettings(4000, 100), changed.Worker);
    }



    [Fact]
    public async Task StartAsync_when_there_is_nothing_to_run_still_creates_the_run()
    {
        var response = await _starter.StartAsync(Scheduled, CancellationToken.None);

        var created = Assert.Single(_store.Created);
        Assert.Empty(created.Searches);
        Assert.Empty(created.Expansion.Requests);
        Assert.Empty(response.SearchIds);
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task StartAsync_when_the_earlier_run_is_finished_starts_and_closes_nothing(RunStatus status)
    {
        _store.Hold(new RunState(Earlier, status, Now.AddMinutes(5), LastClaimUtc: null));

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Null(Assert.Single(_store.Created).EarlierRunToClose);
    }



    [Fact]
    public async Task StartAsync_when_the_earlier_run_was_left_in_progress_names_it_to_be_closed()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, Now, LastClaimUtc: null));

        var response = await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Equal(Earlier, Assert.Single(_store.Created).EarlierRunToClose);
        Assert.NotEqual(Earlier, response.Id);
    }



    [Fact]
    public async Task StartAsync_when_a_worker_holds_a_lease_on_the_earlier_run_is_refused_and_creates_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, Now.AddTicks(1), LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _starter.StartAsync(Scheduled, CancellationToken.None));

        Assert.Same(RunErrors.InProgress, exception.Code);
        Assert.Empty(_store.Created);
        Assert.Equal(Earlier, _store.LastRun!.Id);
    }



    [Fact]
    public async Task ResumeAsync_when_there_is_no_run_returns_null_and_reopens_nothing()
    {
        Assert.Null(await _starter.ResumeAsync(CancellationToken.None));
        Assert.Empty(_store.Reopened);
    }



    [Fact]
    public async Task ResumeAsync_when_the_last_run_succeeded_returns_null_and_reopens_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.Complete, LatestLeaseExpiresUtc: null, LastClaimUtc: null));

        Assert.Null(await _starter.ResumeAsync(CancellationToken.None));
        Assert.Empty(_store.Reopened);
        Assert.Equal(RunStatus.Complete, _store.LastRun!.Status);
    }



    [Theory]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task ResumeAsync_when_the_last_run_did_not_succeed_puts_it_back_in_progress(RunStatus status)
    {
        _store.Hold(new RunState(Earlier, status, Now.AddMinutes(5), LastClaimUtc: null));
        _store.SetWork(Earlier, new RunWork([Theirs, Mine], [Passed], [], []));
        _settings.Set(RunSettings.PolitenessDelayMs, 4000);

        var response = await _starter.ResumeAsync(CancellationToken.None);

        Assert.NotNull(response);
        Assert.Equal(Earlier, response.Id);
        Assert.Equal(RunStatus.InProgress, response.Status);
        Assert.Equal([Theirs, Mine], response.SearchIds);
        Assert.Equal(new WorkerSettings(4000, 750), response.Worker);
        Assert.Equal((Earlier, Now), Assert.Single(_store.Reopened));
        Assert.Empty(_store.Created);
    }



    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    public async Task ResumeAsync_when_the_last_run_was_left_in_progress_and_nobody_holds_it_resumes_it(int? leaseTicksFromNow)
    {
        DateTimeOffset? lease = leaseTicksFromNow is { } ticks ? Now.AddTicks(ticks) : null;
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, lease, LastClaimUtc: null));

        var response = await _starter.ResumeAsync(CancellationToken.None);

        Assert.Equal(Earlier, response!.Id);
        Assert.Equal((Earlier, Now), Assert.Single(_store.Reopened));
    }



    [Fact]
    public async Task ResumeAsync_when_a_worker_holds_a_lease_on_the_run_is_refused_and_reopens_nothing()
    {
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, Now.AddTicks(1), LastClaimUtc: null));

        var exception = await Assert.ThrowsAsync<ErrorCodeException>(() => _starter.ResumeAsync(CancellationToken.None));

        Assert.Same(RunErrors.InProgress, exception.Code);
        Assert.Empty(_store.Reopened);
    }



    [Fact]
    public async Task StartAsync_when_the_request_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => _starter.StartAsync(null!, CancellationToken.None));
    }



    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task StartAsync_when_the_trigger_is_empty_throws_and_creates_nothing(string trigger)
    {
        await Assert.ThrowsAsync<ArgumentException>("request", () => _starter.StartAsync(new StartRunRequest(trigger), CancellationToken.None));

        Assert.Empty(_store.Created);
    }



    [Fact]
    public async Task StartAsync_when_a_search_cannot_run_in_full_tells_its_owner_and_deactivates_a_passed_one()
    {
        var owner = Id(900);
        _names.Hold(Passed, new SearchOwner(owner, "Last autumn"));
        _names.Hold(Offline, new SearchOwner(owner, "Bay week"));
        _names.HoldResort(Bay, "Example Bay Resort");
        _store.Hold(Search(Mine));
        _store.Hold(Search(Passed) with { Window = new OneTimeWindow(Today.AddDays(-9), Today.AddDays(3)) });
        _store.Hold(Search(Offline) with { Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: false)] });

        await _starter.StartAsync(Scheduled, CancellationToken.None);

        Assert.Equal([IssueKind.WindowPassed, IssueKind.ResortOffline], _issues.Raised.Select(issue => issue.Kind));
        Assert.Equal([Passed, Bay], _issues.Raised.Select(issue => issue.TargetId));
        Assert.All
        (
            _issues.Raised,
            issue =>
            {
                Assert.Equal(owner, issue.UserId);
                Assert.Equal(Now, issue.RaisedUtc);
            }
        );
        Assert.Equal([Passed], _names.Deactivated);
        Assert.Equal(3, Assert.Single(_store.Created).Searches.Count);
    }



    [Fact]
    public async Task StartAsync_when_the_run_is_refused_tells_nobody_and_deactivates_nothing()
    {
        _names.Hold(Passed, new SearchOwner(Id(900), "Last autumn"));
        _store.Hold(Search(Passed) with { Window = new OneTimeWindow(Today.AddDays(-9), Today.AddDays(3)) });
        _store.Hold(new RunState(Earlier, RunStatus.InProgress, Now.AddMinutes(1), LastClaimUtc: null));

        await Assert.ThrowsAsync<ErrorCodeException>(() => _starter.StartAsync(Scheduled, CancellationToken.None));

        Assert.Empty(_issues.Raised);
        Assert.Empty(_names.Deactivated);
    }



    private static ActiveSearch Search(Guid id)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [new ActiveSearchResort(Bay, Gateway, IsOnline: true)],
            Window = new OneTimeWindow(March10, March10),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
