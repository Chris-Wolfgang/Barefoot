using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The searches list gives each search its last run, read as the Dashboard reads a run: when it
/// started, how it went, the cheapest total and the change since the run before (DESIGN §4;
/// Barefoot#73). Every other call is the search service's own.
/// </summary>
public sealed class SearchListServiceTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid EarlierPart = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly Guid Unknown = Guid.Parse("51000000-0000-4000-8000-000000000009");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemorySearchStore _searches = new();

    private readonly InMemoryDashboardStore _store = new();

    private readonly InMemoryResultStore _results = new();

    private readonly InMemoryDigestSource _source = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly SearchService _inner;

    private readonly SearchListService _service;



    public SearchListServiceTests()
    {
        var users = new InMemoryUserStore();
        users.Put
        (
            new StoredUser
            {
                Oid = Pat,
                DisplayName = "Example",
                Email = "someone@example.com",
                Role = UserRole.Editor,
                LastSeenUtc = TestClock.DefaultStart,
                DisclaimerVersionAccepted = Terms.CurrentVersion,
                DefaultAdultCount = 2,
                DefaultChildCount = 0,
                DefaultInfantCount = 0,
                Version = 1,
                ActiveSearchCount = 0,
            }
        );
        _searches.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _inner = new SearchService
        (
            new SearchBook(_searches, users, TestClock.Create()),
            new SearchLifecycle(_searches, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            _caller
        );
        _service = new SearchListService(_inner, _store, _results, _source, _caller);
    }



    [Fact]
    public async Task ListAsync_when_a_search_ran_gives_it_its_last_run_with_the_cheapest_total_and_change()
    {
        var winter = await CreateAsync("Winter");
        var summer = await CreateAsync("Summer");
        HoldTwoRuns(winter.Id);
        _store.Recent.Add(Facts(winter.Id, Latest, LatestPart, RunStatus.Complete, Started));

        var page = await ListAsync();

        Assert.Equal([summer.Id, winter.Id], page.Items.Select(search => search.Id));
        Assert.Null(page.Items[0].LastRun);
        Assert.Equal
        (
            new SearchLastRunResponse(LatestPart, Started, RecentResultStatus.Complete, 4800m, -100m),
            page.Items[1].LastRun
        );
        Assert.Equal([summer.Id, winter.Id], _store.LastSearchIds);
        Assert.Equal((2, 2), (page.TotalCount, page.Items.Count));
    }



    [Fact]
    public async Task ListAsync_when_the_last_run_is_in_progress_gives_the_cheapest_total_but_no_change()
    {
        var winter = await CreateAsync("Winter");
        HoldTwoRuns(winter.Id);
        _store.Recent.Add(Facts(winter.Id, Latest, LatestPart, RunStatus.InProgress, Started) with { DoneLookupCount = 1 });

        var page = await ListAsync();

        Assert.Equal
        (
            new SearchLastRunResponse(LatestPart, Started, RecentResultStatus.InProgress, 4800m, ChangeAmount: null),
            Assert.Single(page.Items).LastRun
        );
    }



    [Fact]
    public async Task ListAsync_when_the_last_run_left_the_search_out_gives_it_no_part_and_no_totals()
    {
        var winter = await CreateAsync("Winter");
        HoldTwoRuns(winter.Id);
        _store.Recent.Add(Facts(winter.Id, Latest, LatestPart, RunStatus.Complete, Started) with { SkipReason = "window passed" });

        var page = await ListAsync();

        Assert.Equal
        (
            new SearchLastRunResponse(SearchRunId: null, Started, RecentResultStatus.Skipped, CheapestTotalAmount: null, ChangeAmount: null),
            Assert.Single(page.Items).LastRun
        );
    }



    [Fact]
    public async Task ListAsync_when_what_the_last_run_found_cannot_be_read_gives_the_run_without_totals()
    {
        var winter = await CreateAsync("Winter");
        _store.Recent.Add(Facts(winter.Id, Latest, Unknown, RunStatus.Failed, Started));

        var page = await ListAsync();

        Assert.Equal
        (
            new SearchLastRunResponse(Unknown, Started, RecentResultStatus.Failed, CheapestTotalAmount: null, ChangeAmount: null),
            Assert.Single(page.Items).LastRun
        );
    }



    [Fact]
    public async Task ListAsync_when_the_run_is_of_a_search_not_on_the_page_leaves_every_search_without_one()
    {
        var winter = await CreateAsync("Winter");
        _store.Recent.Add(Facts(Guid.NewGuid(), Latest, LatestPart, RunStatus.Complete, Started));

        var page = await ListAsync();

        Assert.Equal(winter, Assert.Single(page.Items));
    }



    [Fact]
    public async Task ListAsync_when_the_page_is_malformed_refuses_and_reads_no_runs()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListAsync(new SearchFilter(), new PageRequest(Size: 0), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
        Assert.Null(_store.LastSearchIds);
    }



    [Fact]
    public async Task GetAsync_when_given_the_id_of_a_listed_search_answers_it_as_the_search_service_does()
    {
        var winter = await CreateAsync("Winter");

        Assert.Equal(await _inner.GetAsync(winter.Id, CancellationToken.None), await _service.GetAsync(winter.Id, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_followed_by_activate_and_deactivate_moves_the_search_as_the_search_service_does()
    {
        var winter = await CreateAsync("Winter");

        var updated = await _service.UpdateAsync(winter.Id, winter.Version, Complete("Spring"), CancellationToken.None);
        var active = await _service.ActivateAsync(updated.Id, updated.Version, CancellationToken.None);
        var inactive = await _service.DeactivateAsync(active.Id, active.Version, CancellationToken.None);

        Assert.Equal("Spring", updated.Definition.Name);
        Assert.Equal(SearchStatus.Active, active.Status);
        Assert.Equal(SearchStatus.Inactive, inactive.Status);
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_a_Draft_that_never_ran_deletes_it()
    {
        var winter = await CreateAsync("Winter");

        await _service.DeleteAsync(winter.Id, winter.Version, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(winter.Id, CancellationToken.None));
        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("inner", () => new SearchListService(null!, _store, _results, _source, _caller));
        Assert.Throws<ArgumentNullException>("store", () => new SearchListService(_inner, null!, _results, _source, _caller));
        Assert.Throws<ArgumentNullException>("results", () => new SearchListService(_inner, _store, null!, _source, _caller));
        Assert.Throws<ArgumentNullException>("source", () => new SearchListService(_inner, _store, _results, null!, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new SearchListService(_inner, _store, _results, _source, null!));
    }



    private Task<SearchResponse> CreateAsync(string name)
    {
        return _service.CreateAsync(Complete(name), ownerId: null, CancellationToken.None);
    }



    private Task<Page<SearchResponse>> ListAsync()
    {
        return _service.ListAsync(new SearchFilter(), new PageRequest(), CancellationToken.None);
    }



    /// <summary>
    /// Two runs of a search: the latest found a cheapest total of 4800, 100 less than the run before.
    /// </summary>
    private void HoldTwoRuns(Guid searchId)
    {
        _results.HoldSearch(searchId, Pat);
        _results.HoldRun(searchId, Earlier, new ResultRunResponse(EarlierPart, Started.AddDays(-7), RunStatus.Complete));
        _results.HoldRun(searchId, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));
        _source.Hold(Latest, Search(searchId, Started));
        _source.HoldFound(Latest, searchId, [Room(1, 4800m), Room(2, 5100m)]);
        _source.Hold(Earlier, Search(searchId, Started.AddDays(-7)));
        _source.HoldFound(Earlier, searchId, [Room(11, 4900m)]);
        _source.HoldPreviousRun(Latest, searchId, Earlier);
    }



    private static SearchRunFacts Facts
    (
        Guid searchId,
        Guid runId,
        Guid partId,
        RunStatus outcome,
        DateTimeOffset startedUtc
    )
    {
        return new SearchRunFacts
        {
            SearchId = searchId,
            SearchName = "Winter",
            NightCount = 7,
            AdultCount = 2,
            RunId = runId,
            SearchRunId = partId,
            RunStartedUtc = startedUtc,
            Outcome = outcome,
        };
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



    private static DigestSearch Search(Guid searchId, DateTimeOffset startedUtc)
    {
        return new DigestSearch
        {
            SearchId = searchId,
            Name = "Winter",
            OwnerId = Pat,
            OwnerAddress = "pat@example.com",
            ExtraAddresses = [],
            RunStartedUtc = startedUtc,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts =
            [
                new DigestSearchResort(Resort, "AAR", "Alpha Example Resort", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
            ],
        };
    }



    private static FoundRoom Room(byte number, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = Resort,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = "Garden room",
            RoomResultId = new Guid([number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
            RoomCategoryCode = "GARDEN",
            TotalAmount = amount,
        };
    }
}
