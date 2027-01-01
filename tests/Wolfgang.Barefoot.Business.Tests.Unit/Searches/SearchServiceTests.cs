using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The search service sees what the caller's roles let them see, and names the caller as the owner
/// of a search they create for themselves (DESIGN §4).
/// </summary>
public sealed class SearchServiceTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly SearchService _service;



    public SearchServiceTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _users.Put(User(Pat));
        _users.Put(User(Kim));
        _service = new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            _caller
        );
    }



    [Fact]
    public async Task CreateAsync_when_no_owner_is_named_makes_the_signed_in_person_the_owner()
    {
        var created = await _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        Assert.Equal(Pat, created.OwnerId);
        Assert.Equal(SearchStatus.Draft, created.Status);
    }



    [Fact]
    public async Task CreateAsync_when_an_Editor_names_another_owner_refuses_as_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.CreateAsync(Complete("Winter"), Kim, CancellationToken.None));

        Assert.Same(UserErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task CreateAsync_when_an_Admin_names_another_owner_creates_it_for_them()
    {
        _caller.Roles = [AppRoles.Admin];

        var created = await _service.CreateAsync(Complete("Winter"), Kim, CancellationToken.None);

        Assert.Equal(Kim, created.OwnerId);
    }



    [Fact]
    public async Task CreateAsync_when_no_owner_is_named_and_nobody_is_signed_in_refuses_as_not_signed_in()
    {
        _caller.PersonId = null;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None));

        Assert.Same(GeneralErrors.NotSignedIn, refused.Code);
    }



    [Fact]
    public async Task GetAsync_when_the_search_is_another_owners_refuses_an_Editor_and_answers_an_Admin()
    {
        var kims = await CreateForAsync(Kim, "Spring");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(kims.Id, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);

        _caller.Roles = [AppRoles.Admin];

        Assert.Equal(kims.Id, (await _service.GetAsync(kims.Id, CancellationToken.None)).Id);
    }



    [Fact]
    public async Task ListAsync_when_called_lists_only_what_the_caller_sees()
    {
        await CreateForAsync(Pat, "Winter");
        await CreateForAsync(Kim, "Spring");

        var mine = await _service.ListAsync(new SearchFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal(["Winter"], mine.Items.Select(search => search.Definition.Name));

        _caller.Roles = [AppRoles.Admin];

        var everyone = await _service.ListAsync(new SearchFilter(), new PageRequest(), CancellationToken.None);

        Assert.Equal(["Spring", "Winter"], everyone.Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task ListAsync_when_given_a_filter_lists_only_the_searches_it_matches()
    {
        var winter = await _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);
        await _service.CreateAsync(Complete("Summer"), ownerId: null, CancellationToken.None);
        await _service.ActivateAsync(winter.Id, winter.Version, CancellationToken.None);

        var active = await _service.ListAsync(new SearchFilter(Status: SearchStatus.Active), new PageRequest(), CancellationToken.None);
        var found = await _service.ListAsync(new SearchFilter(Find: "summ"), new PageRequest(), CancellationToken.None);

        Assert.Equal(["Winter"], active.Items.Select(search => search.Definition.Name));
        Assert.Equal(["Summer"], found.Items.Select(search => search.Definition.Name));
    }



    [Fact]
    public async Task ListAsync_when_the_filter_is_null_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _service.ListAsync(null!, new PageRequest(), CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_is_the_callers_replaces_the_definition()
    {
        var created = await _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        var updated = await _service.UpdateAsync(created.Id, created.Version, Complete("Summer"), CancellationToken.None);

        Assert.Equal("Summer", updated.Definition.Name);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_callers_search_was_activated_makes_it_Inactive()
    {
        var created = await _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        var active = await _service.ActivateAsync(created.Id, created.Version, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);

        var inactive = await _service.DeactivateAsync(active.Id, active.Version, CancellationToken.None);

        Assert.Equal(SearchStatus.Inactive, inactive.Status);
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_a_Draft_of_the_caller_deletes_it()
    {
        var created = await _service.CreateAsync(Complete("Winter"), ownerId: null, CancellationToken.None);

        await _service.DeleteAsync(created.Id, created.Version, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetAsync(created.Id, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public void Constructor_when_a_dependency_is_null_throws()
    {
        var book = new SearchBook(_store, _users, TestClock.Create());
        var lifecycle = new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create());

        Assert.Throws<ArgumentNullException>("book", () => new SearchService(null!, lifecycle, _caller));
        Assert.Throws<ArgumentNullException>("lifecycle", () => new SearchService(book, null!, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new SearchService(book, lifecycle, null!));
    }



    private Task<SearchResponse> CreateForAsync(Guid owner, string name)
    {
        var service = new SearchService
        (
            new SearchBook(_store, _users, TestClock.Create()),
            new SearchLifecycle(_store, new InMemoryIssueStore(), new InMemorySettings(), TestClock.Create()),
            new TestCaller { PersonId = owner, Roles = [AppRoles.Editor] }
        );

        return service.CreateAsync(Complete(name), ownerId: null, CancellationToken.None);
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



    private static StoredUser User(Guid oid)
    {
        return new StoredUser
        {
            Oid = oid,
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
        };
    }
}
