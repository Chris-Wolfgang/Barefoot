using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory search store keeps the rules of the real one: a name once per owner, a version
/// that moves on with each change, only known rows named, no flight value without flights, and a
/// delete only of a Draft that never ran.
/// </summary>
public sealed class InMemorySearchStoreTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Kim = Id(2);

    private static readonly Guid Alpha = Id(10);

    private static readonly Guid Beta = Id(11);

    private static readonly Guid Field = Id(20);

    private static readonly Guid Other = Id(21);

    private static readonly Guid Club = Id(30);

    private static readonly Guid Oceanview = Id(31);

    private static readonly Guid Suite = Id(32);

    private static readonly Guid Pool = Id(33);

    private static readonly Guid Lee = Id(40);

    private static readonly Guid Sam = Id(41);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task AddAsync_when_the_name_is_free_stores_a_draft_as_the_real_store_gives_it_back()
    {
        var store = Store();
        var definition = Definition("Winter") with { ResortIds = [Beta, Alpha, Beta], RecipientIds = [Sam, Lee] };

        var written = await store.AddAsync(new NewSearch(Pat, definition, Now), CancellationToken.None);

        var search = Assert.IsType<SearchResponse>(written.Search);
        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.Equal(SearchStatus.Draft, search.Status);
        Assert.Equal(1, search.Version);
        Assert.Equal(Pat, search.OwnerId);
        Assert.Equal([Alpha, Beta], search.Definition.ResortIds);
        Assert.Equal([Field, Other], search.Definition.DepartureAirportIds);
        Assert.Equal([Lee, Sam], search.Definition.RecipientIds);
        Assert.Equal([Club], search.Definition.RoomLevelIds);
        Assert.Equal([Oceanview], search.Definition.RoomViewIds);
        Assert.Equal([Suite], search.Definition.RoomTypeIds);
        Assert.Equal([Pool], search.Definition.MustHaveFeatureIds);
        Assert.Equal(search.Id, (await store.FindAsync(search.Id, Visibility.OnlyOf(Pat), CancellationToken.None))?.Id);
    }



    [Fact]
    public async Task AddAsync_when_flights_are_off_keeps_no_flight_value()
    {
        var store = Store();

        var written = await store.AddAsync(new NewSearch(Pat, Definition("Winter") with { IncludeFlights = false }, Now), CancellationToken.None);

        var definition = Assert.IsType<SearchResponse>(written.Search).Definition;
        Assert.Null(definition.Cabin);
        Assert.Empty(definition.DepartureAirportIds);
        Assert.Null(definition.MaxFlightMinutes);
        Assert.Null(definition.MaxStopCount);
    }



    [Fact]
    public async Task AddAsync_when_the_owner_has_the_name_already_stores_nothing()
    {
        var store = Store();
        await store.AddAsync(new NewSearch(Pat, Definition("Winter"), Now), CancellationToken.None);

        var again = await store.AddAsync(new NewSearch(Pat, Definition(" WINTER "), Now), CancellationToken.None);
        var kims = await store.AddAsync(new NewSearch(Kim, Definition("Winter") with { RecipientIds = [] }, Now), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NameTaken), again);
        Assert.Equal(SearchWriteOutcome.Stored, kims.Outcome);
    }



    [Theory]
    [MemberData(nameof(UnknownChoices))]
    public async Task AddAsync_when_the_definition_names_something_it_cannot_refuses_it_and_says_what(string field, Guid choiceId)
    {
        var store = Store();
        var definition = field switch
        {
            nameof(SearchDefinition.ResortIds) => Definition("Winter") with { ResortIds = [choiceId] },
            nameof(SearchDefinition.DepartureAirportIds) => Definition("Winter") with { DepartureAirportIds = [choiceId] },
            nameof(SearchDefinition.RoomLevelIds) => Definition("Winter") with { RoomLevelIds = [choiceId] },
            nameof(SearchDefinition.RoomViewIds) => Definition("Winter") with { RoomViewIds = [choiceId] },
            nameof(SearchDefinition.RoomTypeIds) => Definition("Winter") with { RoomTypeIds = [choiceId] },
            nameof(SearchDefinition.MustHaveFeatureIds) => Definition("Winter") with { MustHaveFeatureIds = [choiceId] },
            _ => Definition("Winter") with { RecipientIds = [choiceId] },
        };

        var written = await store.AddAsync(new NewSearch(Pat, definition, Now), CancellationToken.None);

        Assert.Equal(SearchWrite.ChoiceUnknown(field, choiceId), written);
    }



    [Fact]
    public async Task AddAsync_when_the_search_is_missing_or_the_call_is_cancelled_throws()
    {
        var store = Store();

        await Assert.ThrowsAsync<ArgumentNullException>("search", () => store.AddAsync(null!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.AddAsync(new NewSearch(Pat, Definition("Winter"), Now), Cancelled()));
    }



    [Fact]
    public async Task FindAsync_when_the_search_is_another_owners_gives_it_only_to_one_who_sees_every_owner()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");

        Assert.Null(await store.FindAsync(id, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.Null(await store.FindAsync(Id(999), Visibility.EveryOwner, CancellationToken.None));
        Assert.NotNull(await store.FindAsync(id, Visibility.EveryOwner, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.FindAsync(id, Visibility.EveryOwner, Cancelled()));
    }



    [Fact]
    public async Task ListAsync_when_followed_by_its_cursors_walks_the_names_in_order_with_ties_broken_by_id()
    {
        var store = Store();
        var spring = await AddAsync(store, Pat, "spring");
        var patsWinter = await AddAsync(store, Pat, "Winter");
        var kimsWinter = await AddAsync(store, Kim, "WINTER");
        var winters = new[] { patsWinter, kimsWinter }.Order().ToList();

        var first = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(), Query(size: 2), CancellationToken.None);
        var second = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(), Query(size: 2, after: first.NextCursor), CancellationToken.None);
        var back = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(), Query(size: 2, before: second.PreviousCursor), CancellationToken.None);
        var descending = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(), Query(size: 3, sort: "-name"), CancellationToken.None);

        Assert.Equal([spring, winters[0]], first.Items.Select(search => search.Id));
        Assert.Equal(3, first.TotalCount);
        Assert.Equal([winters[1]], second.Items.Select(search => search.Id));
        Assert.Equal([spring, winters[0]], back.Items.Select(search => search.Id));
        Assert.Equal([winters[1], winters[0], spring], descending.Items.Select(search => search.Id));
    }



    [Fact]
    public async Task ListAsync_when_narrowed_gives_only_the_seen_searches_with_the_status_and_the_text()
    {
        var store = Store();
        var winter = await AddAsync(store, Pat, "Winter");
        var spring = await AddAsync(store, Pat, "Spring", definition => definition with { ResortIds = [Beta], IncludeFlights = false });
        await AddAsync(store, Kim, "Autumn");
        await store.SetStatusAsync(winter, 1, SearchStatus.Active, Visibility.EveryOwner, CancellationToken.None);
        var mine = Visibility.OnlyOf(Pat);

        Assert.Equal([spring, winter], await IdsAsync(store, mine, new SearchFilter()));
        Assert.Equal([winter], await IdsAsync(store, mine, new SearchFilter(SearchStatus.Active)));
        Assert.Equal([spring], await IdsAsync(store, mine, new SearchFilter(Find: " spr ")));
        Assert.Equal([winter], await IdsAsync(store, mine, new SearchFilter(Find: "alpha resort")));
        Assert.Equal([spring], await IdsAsync(store, mine, new SearchFilter(Find: "BBR")));
        Assert.Equal([winter], await IdsAsync(store, mine, new SearchFilter(Find: "xaa")));
        Assert.Empty(await IdsAsync(store, mine, new SearchFilter(Find: "nothing like it")));
    }



    [Fact]
    public async Task ListAsync_when_narrowed_to_an_owner_gives_only_their_searches_and_never_more_than_is_seen()
    {
        var store = Store();
        var winter = await AddAsync(store, Pat, "Winter");
        var autumn = await AddAsync(store, Kim, "Autumn");

        Assert.Equal([autumn], await IdsAsync(store, Visibility.EveryOwner, new SearchFilter(OwnerId: Kim)));
        Assert.Equal([winter], await IdsAsync(store, Visibility.EveryOwner, new SearchFilter(OwnerId: Pat)));
        Assert.Empty(await IdsAsync(store, Visibility.OnlyOf(Pat), new SearchFilter(OwnerId: Kim)));
    }



    [Fact]
    public async Task ListAsync_when_the_filter_or_the_query_is_missing_or_the_call_is_cancelled_throws()
    {
        var store = Store();

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => store.ListAsync(Visibility.EveryOwner, null!, Query(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => store.ListAsync(Visibility.EveryOwner, new SearchFilter(), null!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.ListAsync(Visibility.EveryOwner, new SearchFilter(), Query(), Cancelled()));
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_current_replaces_the_definition_and_moves_the_version_on()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");

        var written = await store.UpdateAsync(id, 1, Definition("Winter break") with { IncludeFlights = false }, Visibility.OnlyOf(Pat), CancellationToken.None);

        var search = Assert.IsType<SearchResponse>(written.Search);
        Assert.Equal(2, search.Version);
        Assert.Equal("Winter break", search.Definition.Name);
        Assert.Empty(search.Definition.DepartureAirportIds);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_is_not_seen_stale_named_wrongly_or_takes_a_name_stores_nothing()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");
        await AddAsync(store, Pat, "Spring");

        Assert.Equal(SearchWriteOutcome.NotFound, (await store.UpdateAsync(id, 1, Definition("Winter"), Visibility.OnlyOf(Kim), CancellationToken.None)).Outcome);
        Assert.Equal(SearchWriteOutcome.Stale, (await store.UpdateAsync(id, 2, Definition("Winter"), Visibility.OnlyOf(Pat), CancellationToken.None)).Outcome);
        Assert.Equal(SearchWriteOutcome.NameTaken, (await store.UpdateAsync(id, 1, Definition("spring"), Visibility.OnlyOf(Pat), CancellationToken.None)).Outcome);
        Assert.Equal(SearchWriteOutcome.ChoiceUnknown, (await store.UpdateAsync(id, 1, Definition("Winter") with { ResortIds = [Id(999)] }, Visibility.OnlyOf(Pat), CancellationToken.None)).Outcome);
        Assert.Equal(SearchWriteOutcome.Stored, (await store.UpdateAsync(id, 1, Definition("WINTER"), Visibility.OnlyOf(Pat), CancellationToken.None)).Outcome);
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_is_missing_or_the_call_is_cancelled_throws()
    {
        var store = Store();

        await Assert.ThrowsAsync<ArgumentNullException>("definition", () => store.UpdateAsync(Id(5), 1, null!, Visibility.EveryOwner, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.UpdateAsync(Id(5), 1, Definition("Winter"), Visibility.EveryOwner, Cancelled()));
    }



    [Fact]
    public async Task SetStatusAsync_when_the_version_is_current_stores_a_new_status_and_keeps_the_version_of_the_same_one()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");

        var active = await store.SetStatusAsync(id, 1, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None);
        var again = await store.SetStatusAsync(id, 2, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal((SearchStatus.Active, 2L), (active.Search!.Status, active.Search.Version));
        Assert.Equal(2, again.Search!.Version);
        Assert.Equal(1, await store.CountActiveAsync(Pat, CancellationToken.None));
        Assert.Equal(0, await store.CountActiveAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task SetStatusAsync_when_the_search_is_not_seen_or_stale_stores_nothing()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NotFound), await store.SetStatusAsync(id, 1, SearchStatus.Active, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.Equal(new SearchWrite(SearchWriteOutcome.Stale), await store.SetStatusAsync(id, 3, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.SetStatusAsync(id, 1, SearchStatus.Active, Visibility.OnlyOf(Pat), Cancelled()));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CountActiveAsync(Pat, Cancelled()));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_a_Draft_that_never_ran_deletes_it()
    {
        var store = Store();
        var id = await AddAsync(store, Pat, "Winter");

        var outcome = await store.DeleteAsync(id, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, outcome);
        Assert.Null(await store.FindAsync(id, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_not_a_Draft_has_run_is_stale_or_not_seen_deletes_nothing()
    {
        var store = Store();
        var active = await AddAsync(store, Pat, "Winter");
        var ran = await AddAsync(store, Pat, "Spring");
        await store.SetStatusAsync(active, 1, SearchStatus.Active, Visibility.EveryOwner, CancellationToken.None);
        store.MarkRan(ran);

        Assert.Equal(SearchWriteOutcome.StatusConflict, await store.DeleteAsync(active, 2, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal(SearchWriteOutcome.StatusConflict, await store.DeleteAsync(ran, 1, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal(SearchWriteOutcome.Stale, await store.DeleteAsync(ran, 2, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal(SearchWriteOutcome.NotFound, await store.DeleteAsync(ran, 1, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.NotNull(await store.FindAsync(ran, Visibility.EveryOwner, CancellationToken.None));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.DeleteAsync(ran, 1, Visibility.OnlyOf(Pat), Cancelled()));
    }



    public static TheoryData<string, Guid> UnknownChoices()
    {
        return new TheoryData<string, Guid>
        {
            { nameof(SearchDefinition.ResortIds), Field },
            { nameof(SearchDefinition.DepartureAirportIds), Alpha },
            { nameof(SearchDefinition.RoomLevelIds), Oceanview },
            { nameof(SearchDefinition.RoomViewIds), Club },
            { nameof(SearchDefinition.RoomTypeIds), Id(999) },
            { nameof(SearchDefinition.MustHaveFeatureIds), Suite },
            { nameof(SearchDefinition.RecipientIds), Id(42) },
            { nameof(SearchDefinition.RecipientIds), Id(999) },
        };
    }



    private static InMemorySearchStore Store()
    {
        var store = new InMemorySearchStore();
        store.HoldResort(Beta, "BBR", "Beta Resort");
        store.HoldResort(Alpha, "AAR", "Alpha Resort");
        store.HoldAirport(Other, "XBB", "Other Field");
        store.HoldAirport(Field, "XAA", "Example Field");
        store.HoldRoomValue(Club, VocabularyKind.RoomLevel, "Club");
        store.HoldRoomValue(Oceanview, VocabularyKind.RoomView, "Oceanview");
        store.HoldRoomValue(Suite, VocabularyKind.RoomType, "Suite");
        store.HoldRoomValue(Pool, VocabularyKind.RoomFeature, "Private pool");
        store.HoldRecipient(Lee, Pat, "lee@example.com");
        store.HoldRecipient(Sam, Pat, "sam@example.com");
        store.HoldRecipient(Id(42), Kim, "lee@example.com");

        return store;
    }



    private static async Task<Guid> AddAsync
    (
        InMemorySearchStore store,
        Guid ownerId,
        string name,
        Func<SearchDefinition, SearchDefinition>? change = null
    )
    {
        var definition = Definition(name) with { RecipientIds = [] };
        var written = await store.AddAsync(new NewSearch(ownerId, change?.Invoke(definition) ?? definition, Now), CancellationToken.None);

        return written.Search!.Id;
    }



    private static async Task<List<Guid>> IdsAsync(InMemorySearchStore store, Visibility visibility, SearchFilter filter)
    {
        var page = await store.ListAsync(visibility, filter, Query(), CancellationToken.None);

        return page
            .Items
            .Select(search => search.Id)
            .ToList();
    }



    private static SearchDefinition Definition(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Beaches,
            ResortIds = [Alpha],
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 1, 10),
            LastCheckIn = new DateOnly(2027, 1, 20),
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Other, Field],
            RoomLevelIds = [Club],
            RoomViewIds = [Oceanview],
            RoomTypeIds = [Suite],
            MustHaveFeatureIds = [Pool],
            MaxFlightMinutes = 400,
            MaxStopCount = 1,
            RecipientIds = [Lee],
        };
    }



    private static PageQuery Query
    (
        int size = 25,
        string? sort = null,
        string? after = null,
        string? before = null
    )
    {
        Assert.True(PageQuery.TryResolve(new PageRequest(after, before, sort, size), SearchLists.Fields, SearchLists.ByName, out var query));

        return query;
    }



    private static CancellationToken Cancelled()
    {
        return new CancellationToken(canceled: true);
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
