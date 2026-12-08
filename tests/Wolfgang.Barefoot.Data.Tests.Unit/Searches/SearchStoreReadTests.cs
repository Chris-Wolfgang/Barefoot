using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// The search store reads one search, and lists the searches one page at a time by keyset on the
/// name, narrowed by status or by text (DESIGN §4; ADR 0012 §5). On SQLite.
/// </summary>
public sealed class SearchStoreReadTests
{
    private static readonly SearchFilter Everything = new();



    [Fact]
    public async Task FindAsync_when_the_search_is_the_callers_gives_it_as_stored()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(PatsWinter, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.NotNull(found);
        Assert.Equal(PatsWinter, found.Id);
        Assert.Equal(Pat, found.OwnerId);
        Assert.Equal(SearchStatus.Active, found.Status);
        Assert.Equal(1, found.Version);
        var definition = found.Definition;
        Assert.Equal("Winter trip", definition.Name);
        Assert.Equal(Brand.Beaches, definition.Brand);
        Assert.Equal(7, definition.NightCount);
        Assert.Equal(2, definition.AdultCount);
        Assert.Equal(1, definition.ChildCount);
        Assert.Equal(1, definition.InfantCount);
        Assert.Equal(WindowKind.Recurring, definition.WindowKind);
        Assert.Equal((12, 20, 1, 5), (definition.RecurringFirstMonth, definition.RecurringFirstDay, definition.RecurringLastMonth, definition.RecurringLastDay));
        Assert.Null(definition.FirstCheckIn);
        Assert.Null(definition.LastCheckIn);
        Assert.True(definition.IncludeFlights);
        Assert.Equal(Cabin.PremiumEconomy, definition.Cabin);
        Assert.Equal(9000.50m, definition.MaxTotalAmount);
        Assert.Equal(90, definition.MaxDriveMinutes);
        Assert.Equal(480, definition.MaxFlightMinutes);
        Assert.Equal(1, definition.MaxStopCount);
        Assert.Equal(75, definition.RunOrder);
    }



    [Fact]
    public async Task FindAsync_when_the_search_names_rows_gives_each_kind_in_the_order_of_its_code_value_or_address()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(PatsWinter, Visibility.OnlyOf(Pat), CancellationToken.None);

        var definition = Assert.IsType<SearchResponse>(found).Definition;
        Assert.Equal([AlphaResort, BetaResort], definition.ResortIds);
        Assert.Equal([FirstAirport, SecondAirport], definition.DepartureAirportIds);
        Assert.Equal([Butler, Club], definition.RoomLevelIds);
        Assert.Equal([Oceanview], definition.RoomViewIds);
        Assert.Equal([Suite], definition.RoomTypeIds);
        Assert.Equal([Pool], definition.MustHaveFeatureIds);
        Assert.Equal([PatsLee, PatsSam], definition.RecipientIds);
    }



    [Fact]
    public async Task FindAsync_when_the_search_has_a_one_time_window_gives_its_dates()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(PatsAutumn, Visibility.OnlyOf(Pat), CancellationToken.None);

        var definition = Assert.IsType<SearchResponse>(found).Definition;
        Assert.Equal(WindowKind.OneTime, definition.WindowKind);
        Assert.Equal(new DateOnly(2027, 9, 1), definition.FirstCheckIn);
        Assert.Equal(new DateOnly(2027, 9, 30), definition.LastCheckIn);
        Assert.Null(definition.RecurringFirstMonth);
        Assert.Empty(definition.RoomLevelIds);
        Assert.Empty(definition.RecipientIds);
    }



    [Fact]
    public async Task FindAsync_when_flights_are_off_gives_no_flight_values_whatever_the_row_holds()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(PatsSpring, Visibility.OnlyOf(Pat), CancellationToken.None);

        var definition = Assert.IsType<SearchResponse>(found).Definition;
        Assert.False(definition.IncludeFlights);
        Assert.Null(definition.Cabin);
        Assert.Empty(definition.DepartureAirportIds);
        Assert.Null(definition.MaxFlightMinutes);
        Assert.Null(definition.MaxStopCount);
    }



    [Fact]
    public async Task FindAsync_when_the_search_is_another_owners_gives_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        Assert.Null(await new SearchStore(context).FindAsync(KimsWinter, Visibility.OnlyOf(Pat), CancellationToken.None));
    }



    [Fact]
    public async Task FindAsync_when_every_owner_is_seen_gives_another_owners_search()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var found = await new SearchStore(context).FindAsync(KimsWinter, Visibility.EveryOwner, CancellationToken.None);

        Assert.Equal(Kim, Assert.IsType<SearchResponse>(found).OwnerId);
    }



    [Fact]
    public async Task FindAsync_when_there_is_no_such_search_gives_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        Assert.Null(await new SearchStore(context).FindAsync(Id(999), Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ListAsync_when_asked_for_the_first_page_gives_the_owners_searches_in_name_order_with_the_total()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), Everything, Query(size: 2), CancellationToken.None);

        Assert.Equal([PatsAutumn, PatsSpring], page.Items.Select(search => search.Id));
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Equal(3, page.TotalCount);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public async Task ListAsync_when_a_search_is_listed_gives_it_with_the_rows_it_names()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(SearchStatus.Active), Query(), CancellationToken.None);

        var search = Assert.Single(page.Items);
        Assert.Equal("Winter trip", search.Definition.Name);
        Assert.Equal([AlphaResort, BetaResort], search.Definition.ResortIds);
        Assert.Equal([PatsLee, PatsSam], search.Definition.RecipientIds);
    }



    [Fact]
    public async Task ListAsync_when_followed_by_its_cursors_walks_the_list_forwards_and_back()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);
        var mine = Visibility.OnlyOf(Pat);

        var first = await store.ListAsync(mine, Everything, Query(size: 2), CancellationToken.None);
        var second = await store.ListAsync(mine, Everything, Query(size: 2, after: first.NextCursor), CancellationToken.None);
        var back = await store.ListAsync(mine, Everything, Query(size: 2, before: second.PreviousCursor), CancellationToken.None);

        Assert.Equal([PatsWinter], second.Items.Select(search => search.Id));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Equal(3, second.TotalCount);
        Assert.Null(second.NextCursor);
        Assert.Equal([PatsAutumn, PatsSpring], back.Items.Select(search => search.Id));
        Assert.Equal(0, back.FirstItemIndex);
    }



    [Fact]
    public async Task ListAsync_when_every_owner_is_seen_breaks_a_tie_in_the_name_by_the_id()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        var first = await store.ListAsync(Visibility.EveryOwner, Everything, Query(size: 3), CancellationToken.None);
        var second = await store.ListAsync(Visibility.EveryOwner, Everything, Query(size: 3, after: first.NextCursor), CancellationToken.None);
        var back = await store.ListAsync(Visibility.EveryOwner, Everything, Query(size: 1, before: second.PreviousCursor), CancellationToken.None);

        Assert.Equal([PatsAutumn, PatsSpring, PatsWinter], first.Items.Select(search => search.Id));
        Assert.Equal([KimsWinter], second.Items.Select(search => search.Id));
        Assert.Equal([PatsWinter], back.Items.Select(search => search.Id));
    }



    [Fact]
    public async Task ListAsync_when_the_sort_is_descending_gives_the_names_from_Z_to_A_and_breaks_ties_the_same_way()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        var first = await store.ListAsync(Visibility.EveryOwner, Everything, Query(size: 1, sort: "-name"), CancellationToken.None);
        var rest = await store.ListAsync(Visibility.EveryOwner, Everything, Query(size: 3, sort: "-name", after: first.NextCursor), CancellationToken.None);

        Assert.Equal([KimsWinter], first.Items.Select(search => search.Id));
        Assert.Equal([PatsWinter, PatsSpring, PatsAutumn], rest.Items.Select(search => search.Id));
    }



    [Fact]
    public async Task ListAsync_when_nothing_is_seen_gives_an_empty_page()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.Nothing, Everything, Query(), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }



    [Theory]
    [InlineData(SearchStatus.Draft, 101)]
    [InlineData(SearchStatus.Active, 100)]
    [InlineData(SearchStatus.Inactive, 102)]
    public async Task ListAsync_when_narrowed_to_a_status_gives_only_the_searches_in_it(SearchStatus status, int expected)
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(status), Query(), CancellationToken.None);

        Assert.Equal([Id(expected)], page.Items.Select(search => search.Id));
    }



    [Theory]
    [InlineData("  getaway ", new[] { 101 })]
    [InlineData("winter", new[] { 100 })]
    [InlineData("aar", new[] { 100 })]
    [InlineData("Alpha Example", new[] { 100 })]
    [InlineData("alpha", new[] { 100 })]
    [InlineData("beta", new[] { 101, 102, 100 })]
    [InlineData("xbb", new[] { 100 })]
    [InlineData("second example", new[] { 100 })]
    [InlineData("exampleton", new[] { 100 })]
    [InlineData("nothing like it", new int[0])]
    public async Task ListAsync_when_asked_to_find_text_gives_the_searches_whose_name_resort_or_airport_contains_it(string find, int[] expected)
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(Find: find), Query(), CancellationToken.None);

        Assert.Equal(expected.Select(Id), page.Items.Select(search => search.Id));
    }



    [Fact]
    public async Task ListAsync_when_the_text_names_an_airport_of_a_search_without_flights_leaves_it_out()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(Find: "XAA"), Query(), CancellationToken.None);

        Assert.DoesNotContain(PatsSpring, page.Items.Select(search => search.Id));
    }



    [Fact]
    public async Task ListAsync_when_narrowed_to_an_owner_gives_only_their_searches()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        var kims = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(OwnerId: Kim), Query(), CancellationToken.None);
        var pats = await store.ListAsync(Visibility.EveryOwner, new SearchFilter(OwnerId: Pat), Query(), CancellationToken.None);

        Assert.Equal([KimsWinter], kims.Items.Select(search => search.Id));
        Assert.Equal(1, kims.TotalCount);
        Assert.Equal(3, pats.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_narrowed_to_an_owner_the_caller_does_not_see_gives_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(OwnerId: Kim), Query(), CancellationToken.None);

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_the_text_is_blank_does_not_narrow_the_list()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync(Visibility.OnlyOf(Pat), new SearchFilter(Find: "  "), Query(), CancellationToken.None);

        Assert.Equal(3, page.TotalCount);
    }



    [Fact]
    public async Task ListAsync_when_the_filter_or_the_query_is_missing_throws()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("filter", () => store.ListAsync(Visibility.EveryOwner, null!, Query(), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => store.ListAsync(Visibility.EveryOwner, Everything, null!, CancellationToken.None));
    }



    [Fact]
    public void Constructor_when_the_database_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new SearchStore(null!));
    }
}
