using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Issues;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// A search moves between Draft, Active and Inactive within the owner's limit of Active searches,
/// and only a Draft that never ran is deleted (Barefoot#71).
/// </summary>
public sealed class SearchLifecycleTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Visibility Mine = Visibility.OnlyOf(Pat);

    private readonly InMemorySearchStore _store = new();

    private readonly InMemorySettings _settings = new();

    private readonly InMemoryIssueStore _issues = new();

    private readonly SearchLifecycle _lifecycle;



    public SearchLifecycleTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _lifecycle = new SearchLifecycle(_store, _issues, _settings, TestClock.Create());
    }



    [Fact]
    public async Task ActivateAsync_when_a_complete_Draft_is_under_the_limit_makes_it_Active()
    {
        var draft = await AddAsync(Pat, "Winter");

        var active = await _lifecycle.ActivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
        Assert.Equal(draft.Version + 1, active.Version);
        Assert.Equal(1, await _store.CountActiveAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_Inactive_makes_it_Active_again()
    {
        var inactive = await DeactivatedAsync(await AddAsync(Pat, "Winter"));

        var active = await _lifecycle.ActivateAsync(inactive.Id, inactive.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_Active_already_changes_nothing()
    {
        var active = await ActivatedAsync(await AddAsync(Pat, "Winter"));

        var again = await _lifecycle.ActivateAsync(active.Id, active.Version, Mine, CancellationToken.None);

        Assert.Equal((SearchStatus.Active, active.Version), (again.Status, again.Version));
    }



    [Fact]
    public async Task ActivateAsync_when_the_owner_is_at_the_limit_refuses_it_naming_the_limit()
    {
        _settings.Set(RunSettings.MaxActiveSearchesPerUser, 2);
        await ActivatedAsync(await AddAsync(Pat, "Winter"));
        await ActivatedAsync(await AddAsync(Pat, "Spring"));
        await ActivatedAsync(await AddAsync(Kim, "Summer"));
        var third = await AddAsync(Pat, "Autumn");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.ActivateAsync(third.Id, third.Version, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.ActiveLimitReached, refused.Code);
        Assert.Equal("An owner may have at most 2 active searches; deactivate one first.", refused.Message);
        Assert.Equal(422, refused.Code.Status);
        Assert.Equal(2, await _store.CountActiveAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task ActivateAsync_when_the_Draft_leaves_something_out_refuses_it()
    {
        var draft = await AddAsync(Pat, "Winter", Complete("Winter") with { ResortIds = [] });

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.ActivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None));

        Assert.Same(SearchErrors.ResortsRequired, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_changed_since_it_was_read_refuses_it_as_stale()
    {
        var draft = await AddAsync(Pat, "Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.ActivateAsync(draft.Id, draft.Version + 1, Mine, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_not_seen_answers_not_found()
    {
        var kims = await AddAsync(Kim, "Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.ActivateAsync(kims.Id, kims.Version, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_Active_makes_it_Inactive()
    {
        var active = await ActivatedAsync(await AddAsync(Pat, "Winter"));

        var inactive = await _lifecycle.DeactivateAsync(active.Id, active.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Inactive, inactive.Status);
        Assert.Equal(0, await _store.CountActiveAsync(Pat, CancellationToken.None));
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_Inactive_already_changes_nothing()
    {
        var inactive = await DeactivatedAsync(await AddAsync(Pat, "Winter"));

        var again = await _lifecycle.DeactivateAsync(inactive.Id, inactive.Version, Mine, CancellationToken.None);

        Assert.Equal((SearchStatus.Inactive, inactive.Version), (again.Status, again.Version));
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_a_Draft_refuses_it_with_a_conflict()
    {
        var draft = await AddAsync(Pat, "Winter");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.DeactivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.StatusConflict, refused.Code);
        Assert.Equal($"Search {draft.Id} is Draft, so it cannot be deactivated.", refused.Message);
        Assert.Equal(409, refused.Code.Status);
    }



    [Fact]
    public async Task DeleteAsync_when_the_Draft_never_ran_deletes_it()
    {
        var draft = await AddAsync(Pat, "Winter");

        await _lifecycle.DeleteAsync(draft.Id, draft.Version, Mine, CancellationToken.None);

        Assert.Null(await _store.FindAsync(draft.Id, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_not_a_Draft_or_has_run_refuses_it_with_a_conflict()
    {
        var active = await ActivatedAsync(await AddAsync(Pat, "Winter"));
        var ran = await AddAsync(Pat, "Spring");
        _store.MarkRan(ran.Id);

        var activeRefused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.DeleteAsync(active.Id, active.Version, Mine, CancellationToken.None));
        var ranRefused = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.DeleteAsync(ran.Id, ran.Version, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotDeletable, activeRefused.Code);
        Assert.Same(SearchStateErrors.NotDeletable, ranRefused.Code);
        Assert.NotNull(await _store.FindAsync(ran.Id, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_stale_or_not_seen_refuses_it()
    {
        var draft = await AddAsync(Pat, "Winter");
        var kims = await AddAsync(Kim, "Winter");

        var stale = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.DeleteAsync(draft.Id, draft.Version + 1, Mine, CancellationToken.None));
        var unseen = await Assert.ThrowsAsync<ErrorCodeException>(() => _lifecycle.DeleteAsync(kims.Id, kims.Version, Mine, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, stale.Code);
        Assert.Same(SearchStateErrors.NotFound, unseen.Code);
    }



    [Fact]
    public void Refuse_when_the_store_answers_what_a_change_of_status_never_gives_throws()
    {
        Assert.Throws<InvalidOperationException>(() => SearchLifecycle.Refuse(SearchWriteOutcome.NameTaken, Pat));
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_Active_already_and_the_owner_is_at_the_limit_gives_it_back()
    {
        _settings.Set(RunSettings.MaxActiveSearchesPerUser, 1);
        var active = await ActivatedAsync(await AddAsync(Pat, "Winter"));

        var again = await _lifecycle.ActivateAsync(active.Id, active.Version, Mine, CancellationToken.None);

        Assert.Equal((SearchStatus.Active, active.Version), (again.Status, again.Version));
    }



    [Fact]
    public void Refuse_when_the_store_answers_what_a_change_of_status_never_gives_names_the_outcome()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => SearchLifecycle.Refuse(SearchWriteOutcome.NameTaken, Pat));

        Assert.Equal("The store answered a change of status with NameTaken, which it does not give.", thrown.Message);
    }



    [Fact]
    public async Task ActivateAsync_when_the_window_has_not_passed_puts_right_the_issue_that_said_it_had()
    {
        var inactive = await DeactivatedAsync(await ActivatedAsync(await AddAsync(Pat, "Winter")));
        await _issues.RaiseAsync(RunIssues.WindowPassed(Pat, inactive.Id, "Winter", TestClock.DefaultStart), CancellationToken.None);

        await _lifecycle.ActivateAsync(inactive.Id, inactive.Version, Mine, CancellationToken.None);

        Assert.Empty(_issues.Open);
    }



    [Fact]
    public async Task ActivateAsync_when_the_window_has_still_passed_leaves_the_issue_open()
    {
        // The window's last check-in, 20 January 2027, is within the minimum lead of four days.
        var lifecycle = new SearchLifecycle(_store, _issues, _settings, TestClock.AtUtc(2027, 1, 18));
        var inactive = await DeactivatedAsync(await ActivatedAsync(await AddAsync(Pat, "Winter")));
        await _issues.RaiseAsync(RunIssues.WindowPassed(Pat, inactive.Id, "Winter", TestClock.DefaultStart), CancellationToken.None);

        var active = await lifecycle.ActivateAsync(inactive.Id, inactive.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
        var open = Assert.Single(_issues.Open);
        Assert.Equal((IssueKind.WindowPassed, inactive.Id), (open.Kind, open.TargetId));
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_has_no_window_issue_leaves_every_other_issue_as_it_was()
    {
        var draft = await AddAsync(Pat, "Winter");
        var other = await AddAsync(Pat, "Summer");
        await _issues.RaiseAsync(RunIssues.WindowPassed(Pat, other.Id, "Summer", TestClock.DefaultStart), CancellationToken.None);
        await _issues.RaiseAsync(RunIssues.ResortOffline(Pat, Resort, "Alpha Example Resort", TestClock.DefaultStart), CancellationToken.None);

        var active = await _lifecycle.ActivateAsync(draft.Id, draft.Version, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
        Assert.Equal(2, _issues.Open.Count);
        Assert.Equal(2, _issues.Raised.Count);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new SearchLifecycle(null!, _issues, _settings, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("issues", () => new SearchLifecycle(_store, null!, _settings, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("settings", () => new SearchLifecycle(_store, _issues, null!, TestClock.Create()));
    }



    private async Task<SearchResponse> AddAsync(Guid ownerId, string name, SearchDefinition? definition = null)
    {
        var written = await _store.AddAsync(new NewSearch(ownerId, definition ?? Complete(name), TestClock.DefaultStart), CancellationToken.None);

        return written.Search!;
    }



    private async Task<SearchResponse> ActivatedAsync(SearchResponse search)
    {
        var written = await _store.SetStatusAsync(search.Id, search.Version, SearchStatus.Active, Visibility.EveryOwner, CancellationToken.None);

        return written.Search!;
    }



    private async Task<SearchResponse> DeactivatedAsync(SearchResponse search)
    {
        var written = await _store.SetStatusAsync(search.Id, search.Version, SearchStatus.Inactive, Visibility.EveryOwner, CancellationToken.None);

        return written.Search!;
    }



    private static SearchDefinition Complete(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Sandals,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
        };
    }
}
