using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The search book reads, lists, creates and changes a person's searches (DESIGN §4; Barefoot#65,
/// #67, #68, #73).
/// </summary>
public sealed class SearchBookTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Lee = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid Resort = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Airport = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Visibility Mine = Visibility.OnlyOf(Pat);

    private readonly InMemorySearchStore _store = new();

    private readonly InMemoryUserStore _users = new();

    private readonly SearchBook _book;



    public SearchBookTests()
    {
        _store.HoldResort(Resort, "AAR", "Alpha Example Resort");
        _store.HoldAirport(Airport, "XAA", "Example Field");
        _users.Put(User(Pat, Terms.CurrentVersion));
        _users.Put(User(Kim, Terms.CurrentVersion));
        _users.Put(User(Lee, disclaimerVersion: null));
        _book = new SearchBook(_store, _users, TestClock.Create());
    }



    [Fact]
    public async Task CreateAsync_when_the_definition_is_complete_stores_it_as_a_Draft()
    {
        var created = await _book.CreateAsync(Pat, Complete("  Winter trip "), Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Draft, created.Status);
        Assert.Equal(Pat, created.OwnerId);
        Assert.Equal(1, created.Version);
        Assert.Equal("Winter trip", created.Definition.Name);
        Assert.Equal([Airport], created.Definition.DepartureAirportIds);
    }



    [Fact]
    public async Task CreateAsync_when_much_is_left_out_stores_a_Draft_all_the_same()
    {
        var draft = new SearchDefinition
        {
            Name = "Some day",
            Brand = Brand.NotSet,
            NightCount = 0,
            AdultCount = 2,
            WindowKind = WindowKind.NotSet,
            IncludeFlights = true,
        };

        var created = await _book.CreateAsync(Pat, draft, Mine, CancellationToken.None);

        Assert.Equal(SearchStatus.Draft, created.Status);
        Assert.Empty(created.Definition.ResortIds);
    }



    [Fact]
    public async Task CreateAsync_when_no_adults_are_entered_takes_the_party_from_the_owners_profile()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter") with { AdultCount = 0 }, Mine, CancellationToken.None);

        Assert.Equal((3, 1, 1), (created.Definition.AdultCount, created.Definition.ChildCount, created.Definition.InfantCount));
    }



    [Fact]
    public async Task CreateAsync_when_no_adults_are_entered_for_Sandals_takes_only_the_adults_from_the_profile()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter") with { Brand = Brand.Sandals, AdultCount = 0 }, Mine, CancellationToken.None);

        Assert.Equal((3, 0, 0), (created.Definition.AdultCount, created.Definition.ChildCount, created.Definition.InfantCount));
    }



    [Fact]
    public async Task CreateAsync_when_young_travellers_are_entered_without_adults_keeps_them()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter") with { AdultCount = 0, InfantCount = 2 }, Mine, CancellationToken.None);

        Assert.Equal((3, 0, 2), (created.Definition.AdultCount, created.Definition.ChildCount, created.Definition.InfantCount));
    }



    [Fact]
    public async Task CreateAsync_when_adults_are_entered_keeps_them()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter") with { AdultCount = 1 }, Mine, CancellationToken.None);

        Assert.Equal((1, 0, 0), (created.Definition.AdultCount, created.Definition.ChildCount, created.Definition.InfantCount));
    }



    [Fact]
    public async Task CreateAsync_when_flights_are_off_stores_and_gives_no_flight_value()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter") with { IncludeFlights = false }, Mine, CancellationToken.None);

        Assert.Null(created.Definition.Cabin);
        Assert.Empty(created.Definition.DepartureAirportIds);
        Assert.Null(created.Definition.MaxFlightMinutes);
        Assert.Null(created.Definition.MaxStopCount);
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_has_the_name_already_refuses_it_with_a_conflict()
    {
        await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Pat, Complete(" WINTER "), Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NameTaken, refused.Code);
        Assert.Equal("You already have a search named 'WINTER'.", refused.Message);
        Assert.Equal(409, refused.Code.Status);
    }



    [Fact]
    public async Task CreateAsync_when_a_resort_is_unknown_refuses_it_naming_the_field()
    {
        var unknown = Guid.Parse("10000000-0000-4000-8000-000000000099");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Pat, Complete("Winter") with { ResortIds = [unknown] }, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.ChoiceUnknown, refused.Code);
        Assert.Equal($"ResortIds names {unknown}, which cannot be chosen.", refused.Message);
    }



    [Fact]
    public async Task CreateAsync_when_a_value_is_wrong_refuses_it_even_for_a_Draft()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Pat, Complete("Winter") with { NightCount = 90 }, Mine, CancellationToken.None));

        Assert.Same(SearchErrors.NightsTooMany, refused.Code);
    }



    [Fact]
    public async Task CreateAsync_when_an_Admin_creates_for_someone_else_stores_it_for_them()
    {
        var created = await _book.CreateAsync(Kim, Complete("Winter"), Visibility.EveryOwner, CancellationToken.None);

        Assert.Equal(Kim, created.OwnerId);
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_is_not_seen_or_never_signed_in_refuses_it_as_not_found()
    {
        var unseen = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Kim, Complete("Winter"), Mine, CancellationToken.None));
        var unknown = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Guid.Empty, Complete("Winter"), Visibility.EveryOwner, CancellationToken.None));

        Assert.Same(UserErrors.NotFound, unseen.Code);
        Assert.Same(UserErrors.NotFound, unknown.Code);
    }



    [Fact]
    public async Task CreateAsync_when_the_owner_has_not_accepted_the_terms_refuses_it()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.CreateAsync(Lee, Complete("Winter"), Visibility.EveryOwner, CancellationToken.None));

        Assert.Same(SearchStateErrors.OwnerCannotOwn, refused.Code);
    }



    [Fact]
    public async Task CreateAsync_when_the_definition_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => _book.CreateAsync(Pat, null!, Mine, CancellationToken.None));
    }



    [Fact]
    public async Task GetAsync_when_the_search_is_seen_gives_it()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);

        var read = await _book.GetAsync(created.Id, Mine, CancellationToken.None);

        Assert.Equal(created.Id, read.Id);
    }



    [Fact]
    public async Task GetAsync_when_the_search_is_another_owners_answers_not_found()
    {
        var created = await _book.CreateAsync(Kim, Complete("Winter"), Visibility.EveryOwner, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.GetAsync(created.Id, Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
        Assert.Equal(404, refused.Code.Status);
    }



    [Fact]
    public async Task ListAsync_when_asked_gives_the_seen_searches_narrowed_and_in_name_order()
    {
        await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);
        await _book.CreateAsync(Pat, Complete("autumn") with { IncludeFlights = false }, Mine, CancellationToken.None);
        await _book.CreateAsync(Kim, Complete("Spring"), Visibility.EveryOwner, CancellationToken.None);

        var mine = await _book.ListAsync(Mine, new SearchFilter(), new PageRequest(), CancellationToken.None);
        var found = await _book.ListAsync(Mine, new SearchFilter(Find: "xaa"), new PageRequest(), CancellationToken.None);
        var everyone = await _book.ListAsync(Visibility.EveryOwner, new SearchFilter(), new PageRequest(Sort: "-name"), CancellationToken.None);

        Assert.Equal(["autumn", "Winter"], mine.Items.Select(search => search.Definition.Name));
        Assert.Equal(["Winter"], found.Items.Select(search => search.Definition.Name));
        Assert.Equal(["Winter", "Spring", "autumn"], everyone.Items.Select(search => search.Definition.Name));
    }



    [Theory]
    [InlineData("status", null)]
    [InlineData(null, "not a cursor")]
    public async Task ListAsync_when_the_page_is_not_valid_refuses_it(string? sort, string? after)
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.ListAsync(Mine, new SearchFilter(), new PageRequest(After: after, Sort: sort), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListAsync_when_the_filter_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _book.ListAsync(Mine, null!, new PageRequest(), CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_current_replaces_the_definition()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);

        var changed = await _book.UpdateAsync(created.Id, created.Version, Complete(" Winter break ") with { MaxTotalAmount = 8000m }, Mine, CancellationToken.None);

        Assert.Equal(2, changed.Version);
        Assert.Equal("Winter break", changed.Definition.Name);
        Assert.Equal(8000m, changed.Definition.MaxTotalAmount);
        Assert.Equal(SearchStatus.Draft, changed.Status);
    }



    [Fact]
    public async Task UpdateAsync_when_a_search_that_ran_leaves_something_out_refuses_it()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);
        var active = (await _store.SetStatusAsync(created.Id, created.Version, SearchStatus.Active, Mine, CancellationToken.None)).Search!;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.UpdateAsync(created.Id, active.Version, Complete("Winter") with { DepartureAirportIds = [] }, Mine, CancellationToken.None));

        Assert.Same(SearchErrors.AirportsRequired, refused.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_changed_since_it_was_read_refuses_it_as_stale()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.UpdateAsync(created.Id, created.Version + 1, Complete("Winter"), Mine, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_name_is_another_of_the_owners_searches_refuses_it_with_a_conflict()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);
        await _book.CreateAsync(Pat, Complete("Spring"), Mine, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.UpdateAsync(created.Id, created.Version, Complete("spring"), Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NameTaken, refused.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_is_not_seen_answers_not_found()
    {
        var created = await _book.CreateAsync(Kim, Complete("Winter"), Visibility.EveryOwner, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.UpdateAsync(created.Id, created.Version, Complete("Winter"), Mine, CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => _book.UpdateAsync(Pat, 1, null!, Mine, CancellationToken.None));
    }



    [Fact]
    public void Accepted_when_the_store_lost_the_search_or_found_it_stale_refuses_with_not_found_or_stale()
    {
        var entry = Complete("Winter");

        var lost = Assert.Throws<ErrorCodeException>(() => SearchBook.Accepted(new SearchWrite(SearchWriteOutcome.NotFound), Pat, entry));
        var stale = Assert.Throws<ErrorCodeException>(() => SearchBook.Accepted(new SearchWrite(SearchWriteOutcome.Stale), Pat, entry));

        Assert.Same(SearchStateErrors.NotFound, lost.Code);
        Assert.Same(PreconditionErrors.Failed, stale.Code);
    }



    [Fact]
    public void Accepted_when_the_store_answers_what_a_write_of_a_definition_never_gives_throws()
    {
        Assert.Throws<InvalidOperationException>(() => SearchBook.Accepted(new SearchWrite(SearchWriteOutcome.StatusConflict), Pat, Complete("Winter")));
    }



    [Fact]
    public async Task ListAsync_when_the_filter_is_missing_and_the_page_is_not_valid_throws_for_the_filter()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => _book.ListAsync(Mine, null!, new PageRequest(Sort: "status"), CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_changed_and_a_value_is_wrong_refuses_it_as_stale_before_reading_the_definition()
    {
        var created = await _book.CreateAsync(Pat, Complete("Winter"), Mine, CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _book.UpdateAsync(created.Id, created.Version + 1, Complete("Winter") with { NightCount = 90 }, Mine, CancellationToken.None));

        Assert.Same(PreconditionErrors.Failed, refused.Code);
    }



    [Fact]
    public void Accepted_when_the_store_answers_what_a_write_of_a_definition_never_gives_names_the_outcome()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => SearchBook.Accepted(new SearchWrite(SearchWriteOutcome.StatusConflict), Pat, Complete("Winter")));

        Assert.Equal("The store answered a write with StatusConflict, which a write of a definition does not give.", thrown.Message);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new SearchBook(null!, _users, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("users", () => new SearchBook(_store, null!, TestClock.Create()));
        Assert.Throws<ArgumentNullException>("clock", () => new SearchBook(_store, _users, null!));
    }



    private static SearchDefinition Complete(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Beaches,
            ResortIds = [Resort],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Airport],
            MaxFlightMinutes = 480,
            MaxStopCount = 1,
        };
    }



    private static StoredUser User(Guid oid, int? disclaimerVersion)
    {
        return new StoredUser
        {
            Oid = oid,
            DisplayName = "Example",
            Email = "someone@example.com",
            Role = UserRole.Editor,
            LastSeenUtc = TestClock.DefaultStart,
            DisclaimerVersionAccepted = disclaimerVersion,
            DefaultAdultCount = 3,
            DefaultChildCount = 1,
            DefaultInfantCount = 1,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
