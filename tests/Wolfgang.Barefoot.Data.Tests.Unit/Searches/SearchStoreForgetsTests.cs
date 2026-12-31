using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// Whatever a write of a search ends in, the store's context is left tracking nothing, so the next
/// write on it reads every row again (ADR 0004 §10). A write refused before its save, on an old
/// version, a choice the owner cannot name, a name the owner has or a search that cannot be deleted,
/// forgets the search it read too. On SQLite.
/// </summary>
public sealed class SearchStoreForgetsTests
{
    private static readonly DateTimeOffset Created = Now.AddDays(1);



    [Fact]
    public async Task AddAsync_when_the_search_is_stored_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).AddAsync(new NewSearch(Kim, Definition("Summer"), Created), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task AddAsync_when_the_same_name_is_added_at_the_same_moment_tracks_nothing()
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

        Assert.Equal(SearchWriteOutcome.NameTaken, written.Outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task UpdateAsync_when_the_search_changes_between_its_read_and_its_save_tracks_nothing()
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

        Assert.Equal(SearchWriteOutcome.Stale, written.Outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task DeleteAsync_when_the_Draft_is_deleted_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task DeleteAsync_when_a_run_takes_the_Draft_between_the_check_and_the_delete_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                other.Runs.Add(new Run { Id = Id(500), Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
                other.MatrixRuns.Add
                (
                    new MatrixRun
                    {
                        Id = Id(501),
                        RunId = Id(500),
                        SearchMatrixId = PatsAutumn,
                        FirstCheckIn = new DateOnly(2027, 9, 1),
                        LastCheckIn = new DateOnly(2027, 9, 30),
                        Stage = SearchRunStage.Exploded,
                    }
                );
                await other.SaveChangesAsync();
            }
        );

        var outcome = await new SearchStore(overtaken).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.StatusConflict, outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_changes_between_the_check_and_the_delete_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SearchStore(other).SetStatusAsync(PatsAutumn, 1, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None);
            }
        );

        var outcome = await new SearchStore(overtaken).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stale, outcome);
        Assert.Empty(overtaken.ChangeTracker.Entries());
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_old_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Winter trip") with { RecipientIds = [] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 99, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stale, written.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task UpdateAsync_when_the_definition_names_a_choice_the_owner_cannot_name_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        // Kim's recipient is not one Pat can name.
        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, Definition("Winter trip"), Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.ChoiceUnknown, written.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task UpdateAsync_when_the_owner_has_the_name_already_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var definition = Definition("Spring") with { RecipientIds = [] };

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, definition, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.NameTaken, written.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task SetStatusAsync_when_the_version_is_old_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).SetStatusAsync(PatsWinter, 99, SearchStatus.Inactive, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stale, written.Outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task DeleteAsync_when_the_version_is_old_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(PatsAutumn, 99, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stale, outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_not_a_Draft_tracks_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(PatsWinter, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.StatusConflict, outcome);
        Assert.Empty(context.ChangeTracker.Entries());
    }



    [Fact]
    public async Task UpdateAsync_when_a_write_on_the_same_context_was_refused_reads_the_version_stored_since()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);
        var refused = await store.SetStatusAsync(PatsWinter, 99, SearchStatus.Inactive, Visibility.OnlyOf(Pat), CancellationToken.None);
        await using (var other = database.NewContext())
        {
            await new SearchStore(other).SetStatusAsync(PatsWinter, 1, SearchStatus.Inactive, Visibility.OnlyOf(Pat), CancellationToken.None);
        }

        var written = await store.SetStatusAsync(PatsWinter, 2, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stale, refused.Outcome);
        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
    }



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
}
