using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// The search store stores a new search and replaces the definition of one, with the rows it
/// names; a name is unique per owner and a change names the version it was read at (DESIGN §4;
/// ADR 0004 §5; ADR 0012 §3). On SQLite.
/// </summary>
public sealed class SearchStoreWriteTests
{
    private static readonly DateTimeOffset Created = Now.AddDays(1);



    [Fact]
    public async Task AddAsync_when_the_name_is_free_stores_a_draft_and_gives_it_back_as_stored()
    {
        await using var database = await CreateAsync();
        SearchWrite written;

        await using (var context = database.NewContext())
        {
            written = await new SearchStore(context).AddAsync(new NewSearch(Kim, Definition("Summer"), Created), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var search = Assert.IsType<SearchResponse>(written.Search);
        var stored = await check.SearchMatrices.SingleAsync(row => row.Id == search.Id);
        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.Equal(Kim, search.OwnerId);
        Assert.Equal(SearchStatus.Draft, search.Status);
        Assert.Equal(1, search.Version);
        Assert.Equal("Summer", search.Definition.Name);
        Assert.Equal([AlphaResort, BetaResort], search.Definition.ResortIds);
        Assert.Equal([FirstAirport], search.Definition.DepartureAirportIds);
        Assert.Equal([Club], search.Definition.RoomLevelIds);
        Assert.Equal([Pool], search.Definition.MustHaveFeatureIds);
        Assert.Equal([KimsLee], search.Definition.RecipientIds);
        Assert.Equal(Cabin.Economy, search.Definition.Cabin);
        Assert.Equal(25, search.Definition.RunOrder);
        Assert.Equal("SUMMER", stored.NormalizedName);
        Assert.Equal(Created, stored.CreatedUtc);
        Assert.Equal(Created, stored.ModifiedAtUtc);
    }



    [Fact]
    public async Task AddAsync_when_flights_are_off_stores_no_flight_value()
    {
        await using var database = await CreateAsync();
        var definition = Definition("Summer") with { IncludeFlights = false };
        SearchWrite written;

        await using (var context = database.NewContext())
        {
            written = await new SearchStore(context).AddAsync(new NewSearch(Kim, definition, Created), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var id = Assert.IsType<SearchResponse>(written.Search).Id;
        var stored = await check.SearchMatrices.SingleAsync(row => row.Id == id);
        Assert.Null(stored.Cabin);
        Assert.Null(stored.MaxFlightMinutes);
        Assert.Null(stored.MaxStopCount);
        Assert.False(await check.SearchDepartureAirports.AnyAsync(link => link.SearchMatrixId == id));
    }



    [Fact]
    public async Task AddAsync_when_a_row_is_named_twice_stores_it_once()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Summer") with { ResortIds = [AlphaResort, AlphaResort] };

        var written = await new SearchStore(context).AddAsync(new NewSearch(Kim, definition, Created), CancellationToken.None);

        Assert.Equal([AlphaResort], Assert.IsType<SearchResponse>(written.Search).Definition.ResortIds);
    }



    [Theory]
    [InlineData("Winter trip")]
    [InlineData("  winter TRIP ")]
    public async Task AddAsync_when_the_owner_has_the_name_already_stores_nothing(string name)
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).AddAsync(new NewSearch(Pat, Definition(name) with { RecipientIds = [] }, Created), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NameTaken), written);
        Assert.Equal(3, await context.SearchMatrices.CountAsync(search => search.OwnerId == Pat));
    }



    [Fact]
    public async Task AddAsync_when_only_another_owner_has_the_name_stores_it()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).AddAsync(new NewSearch(Kim, Definition("Spring"), Created), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
    }



    [Fact]
    public async Task AddAsync_when_the_same_name_is_added_at_the_same_moment_answers_the_second_as_taken()
    {
        await using var database = await CreateAsync();
        var search = new NewSearch(Kim, Definition("Summer"), Created);
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SearchStore(other).AddAsync(search, CancellationToken.None);
            }
        );

        var written = await new SearchStore(overtaken).AddAsync(search, CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(SearchWriteOutcome.NameTaken, written.Outcome);
        Assert.Equal(2, await check.SearchMatrices.CountAsync(stored => stored.OwnerId == Kim));
    }



    [Fact]
    public async Task AddAsync_when_the_database_refuses_for_another_reason_throws()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Summer") with { RecipientIds = [] };

        await Assert.ThrowsAsync<DbUpdateException>
        (
            () => new SearchStore(context).AddAsync(new NewSearch(Id(999), definition, Created), CancellationToken.None)
        );
    }



    [Theory]
    [MemberData(nameof(UnknownChoices))]
    public async Task AddAsync_when_the_definition_names_something_it_cannot_refuses_it_and_says_what(string field, Guid choiceId)
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).AddAsync(new NewSearch(Kim, WithChoice(field, choiceId), Created), CancellationToken.None);

        Assert.Equal(SearchWrite.ChoiceUnknown(field, choiceId), written);
        Assert.Equal(1, await context.SearchMatrices.CountAsync(search => search.OwnerId == Kim));
    }



    [Fact]
    public async Task AddAsync_when_the_search_is_missing_throws()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>("search", () => new SearchStore(context).AddAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_current_replaces_the_definition_and_the_rows_it_names()
    {
        await using var database = await CreateAsync();
        var definition = Definition("Winter break") with { RecipientIds = [PatsSam], ResortIds = [BetaResort] };
        SearchWrite written;

        await using (var context = database.NewContext())
        {
            written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var search = Assert.IsType<SearchResponse>(written.Search);
        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.Equal(SearchStatus.Active, search.Status);
        Assert.Equal(2, search.Version);
        Assert.Equal("Winter break", search.Definition.Name);
        Assert.Equal([BetaResort], search.Definition.ResortIds);
        Assert.Equal([FirstAirport], search.Definition.DepartureAirportIds);
        Assert.Equal([Club], search.Definition.RoomLevelIds);
        Assert.Empty(search.Definition.RoomViewIds);
        Assert.Equal([PatsSam], search.Definition.RecipientIds);
        Assert.Equal(Now, (await check.SearchMatrices.SingleAsync(row => row.Id == PatsWinter)).CreatedUtc);
    }



    [Fact]
    public async Task UpdateAsync_when_only_the_rows_it_names_change_moves_the_version_on()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);
        var read = (await store.FindAsync(PatsWinter, Visibility.OnlyOf(Pat), CancellationToken.None))!;

        var written = await store.UpdateAsync(PatsWinter, read.Version, read.Definition with { RecipientIds = [PatsLee] }, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(2, Assert.IsType<SearchResponse>(written.Search).Version);
    }



    [Fact]
    public async Task UpdateAsync_when_flights_are_turned_off_drops_the_airports_and_the_flight_values()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Winter trip") with { IncludeFlights = false, RecipientIds = [] };

        await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        var stored = await context.SearchMatrices.AsNoTracking().SingleAsync(row => row.Id == PatsWinter);
        Assert.Null(stored.Cabin);
        Assert.Null(stored.MaxFlightMinutes);
        Assert.Null(stored.MaxStopCount);
        Assert.False(await context.SearchDepartureAirports.AnyAsync(link => link.SearchMatrixId == PatsWinter));
    }



    [Fact]
    public async Task UpdateAsync_when_the_name_only_changes_case_keeps_it()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("WINTER Trip") with { RecipientIds = [] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal("WINTER Trip", Assert.IsType<SearchResponse>(written.Search).Definition.Name);
    }



    [Fact]
    public async Task UpdateAsync_when_another_search_of_the_owner_has_the_name_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Spring") with { RecipientIds = [] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NameTaken), written);
    }



    [Fact]
    public async Task UpdateAsync_when_another_search_takes_the_name_at_the_same_moment_answers_it_as_taken()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SearchStore(other).UpdateAsync(PatsSpring, 1, Definition("Summer") with { RecipientIds = [] }, Visibility.OnlyOf(Pat), CancellationToken.None);
            }
        );

        var written = await new SearchStore(overtaken).UpdateAsync(PatsWinter, 1, Definition("Summer") with { RecipientIds = [] }, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.NameTaken, written.Outcome);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_changed_since_it_was_read_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Winter trip") with { RecipientIds = [] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 2, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.Stale), written);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_changes_between_its_read_and_its_save_stores_nothing()
    {
        await using var database = await CreateAsync();
        var definition = Definition("Winter trip") with { RecipientIds = [] };
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SearchStore(other).UpdateAsync(PatsWinter, 1, definition with { NightCount = 5 }, Visibility.OnlyOf(Pat), CancellationToken.None);
            }
        );

        var written = await new SearchStore(overtaken).UpdateAsync(PatsWinter, 1, definition with { NightCount = 9 }, Visibility.OnlyOf(Pat), CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(SearchWriteOutcome.Stale, written.Outcome);
        Assert.Equal(5, (await check.SearchMatrices.SingleAsync(row => row.Id == PatsWinter)).NightCount);
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_is_not_seen_or_not_there_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);
        var definition = Definition("Winter trip") with { RecipientIds = [] };

        Assert.Equal(SearchWriteOutcome.NotFound, (await store.UpdateAsync(KimsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None)).Outcome);
        Assert.Equal(SearchWriteOutcome.NotFound, (await store.UpdateAsync(Id(999), 1, definition, Visibility.EveryOwner, CancellationToken.None)).Outcome);
    }



    [Fact]
    public async Task UpdateAsync_when_every_owner_is_seen_changes_another_owners_search_by_that_owners_rules()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        var others = await store.UpdateAsync(KimsWinter, 1, Definition("Kim's winter") with { RecipientIds = [PatsLee] }, Visibility.EveryOwner, CancellationToken.None);
        var own = await store.UpdateAsync(KimsWinter, 1, Definition("Kim's winter"), Visibility.EveryOwner, CancellationToken.None);

        Assert.Equal(SearchWrite.ChoiceUnknown(nameof(SearchDefinition.RecipientIds), PatsLee), others);
        Assert.Equal(Kim, Assert.IsType<SearchResponse>(own.Search).OwnerId);
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_names_something_it_cannot_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Winter trip") with { RecipientIds = [], ResortIds = [Id(998)] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWrite.ChoiceUnknown(nameof(SearchDefinition.ResortIds), Id(998)), written);
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_is_missing_throws()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "definition",
            () => new SearchStore(context).UpdateAsync(PatsWinter, 1, null!, Visibility.OnlyOf(Pat), CancellationToken.None)
        );
    }



    public static TheoryData<string, Guid> UnknownChoices()
    {
        return new TheoryData<string, Guid>
        {
            { nameof(SearchDefinition.ResortIds), Id(998) },
            { nameof(SearchDefinition.DepartureAirportIds), Id(998) },
            { nameof(SearchDefinition.DepartureAirportIds), AlphaResort },
            { nameof(SearchDefinition.RoomLevelIds), Oceanview },
            { nameof(SearchDefinition.RoomViewIds), Club },
            { nameof(SearchDefinition.RoomTypeIds), Id(998) },
            { nameof(SearchDefinition.MustHaveFeatureIds), Suite },
            { nameof(SearchDefinition.RecipientIds), PatsLee },
            { nameof(SearchDefinition.RecipientIds), Id(998) },
        };
    }



    /// <summary>A definition for Kim that names one of each kind of row.</summary>
    private static SearchDefinition Definition(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Beaches,
            ResortIds = [BetaResort, AlphaResort],
            NightCount = 5,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 6, 1),
            LastCheckIn = new DateOnly(2027, 6, 30),
            IncludeFlights = true,
            Cabin = Cabin.Economy,
            DepartureAirportIds = [FirstAirport],
            RoomLevelIds = [Club],
            MustHaveFeatureIds = [Pool],
            MaxFlightMinutes = 300,
            MaxStopCount = 0,
            RecipientIds = [KimsLee],
            RunOrder = 25,
        };
    }



    /// <summary>Kim's definition with one more row named in one of its lists.</summary>
    private static SearchDefinition WithChoice(string field, Guid id)
    {
        var definition = Definition("Summer");

        return field switch
        {
            nameof(SearchDefinition.ResortIds) => definition with { ResortIds = [AlphaResort, id] },
            nameof(SearchDefinition.DepartureAirportIds) => definition with { DepartureAirportIds = [FirstAirport, id] },
            nameof(SearchDefinition.RoomLevelIds) => definition with { RoomLevelIds = [Club, id] },
            nameof(SearchDefinition.RoomViewIds) => definition with { RoomViewIds = [id] },
            nameof(SearchDefinition.RoomTypeIds) => definition with { RoomTypeIds = [id] },
            nameof(SearchDefinition.MustHaveFeatureIds) => definition with { MustHaveFeatureIds = [Pool, id] },
            _ => definition with { RecipientIds = [KimsLee, id] },
        };
    }
}
