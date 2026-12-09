using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// The search store counts an owner's Active searches, puts a search into a status, and deletes a
/// Draft that never ran (DESIGN §4; Barefoot#71). On SQLite.
/// </summary>
public sealed class SearchStoreStatusTests
{
    [Fact]
    public async Task CountActiveAsync_when_asked_counts_the_Active_searches_of_that_owner_only()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        Assert.Equal(1, await store.CountActiveAsync(Pat, CancellationToken.None));
        Assert.Equal(0, await store.CountActiveAsync(Kim, CancellationToken.None));
    }



    [Fact]
    public async Task SetStatusAsync_when_the_version_is_current_stores_the_status_and_moves_the_version_on()
    {
        await using var database = await CreateAsync();
        SearchWrite written;

        await using (var context = database.NewContext())
        {
            written = await new SearchStore(context).SetStatusAsync(PatsWinter, 1, SearchStatus.Inactive, Visibility.OnlyOf(Pat), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var search = Assert.IsType<SearchResponse>(written.Search);
        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.Equal(SearchStatus.Inactive, search.Status);
        Assert.Equal(2, search.Version);
        Assert.Equal([AlphaResort, BetaResort], search.Definition.ResortIds);
        Assert.Equal(SearchStatus.Inactive, (await check.SearchMatrices.SingleAsync(row => row.Id == PatsWinter)).Status);
    }



    [Fact]
    public async Task SetStatusAsync_when_the_search_is_not_seen_or_not_there_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NotFound), await store.SetStatusAsync(KimsWinter, 1, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal(new SearchWrite(SearchWriteOutcome.NotFound), await store.SetStatusAsync(Id(999), 1, SearchStatus.Active, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task SetStatusAsync_when_the_search_changed_since_it_was_read_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var written = await new SearchStore(context).SetStatusAsync(PatsWinter, 7, SearchStatus.Inactive, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.Stale), written);
    }



    [Fact]
    public async Task SetStatusAsync_when_the_search_changes_between_its_read_and_its_save_stores_nothing()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                await new SearchStore(other).SetStatusAsync(PatsSpring, 1, SearchStatus.Active, Visibility.OnlyOf(Pat), CancellationToken.None);
            }
        );

        var written = await new SearchStore(overtaken).SetStatusAsync(PatsSpring, 1, SearchStatus.Draft, Visibility.OnlyOf(Pat), CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(SearchWriteOutcome.Stale, written.Outcome);
        Assert.Equal(SearchStatus.Active, (await check.SearchMatrices.SingleAsync(row => row.Id == PatsSpring)).Status);
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_a_Draft_that_never_ran_deletes_it_with_the_rows_it_names()
    {
        await using var database = await CreateAsync();
        SearchWriteOutcome outcome;

        await using (var context = database.NewContext())
        {
            outcome = await new SearchStore(context).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);
        }

        await using var check = database.NewContext();
        Assert.Equal(SearchWriteOutcome.Stored, outcome);
        Assert.False(await check.SearchMatrices.AnyAsync(row => row.Id == PatsAutumn));
        Assert.False(await check.SearchResorts.AnyAsync(link => link.SearchMatrixId == PatsAutumn));
        Assert.Equal(3, await check.SearchMatrices.CountAsync());
    }



    [Fact]
    public async Task DeleteAsync_when_every_row_kind_is_named_deletes_them_all()
    {
        await using var database = await CreateAsync();
        await using (var draft = database.NewContext())
        {
            var winter = await draft.SearchMatrices.SingleAsync(row => row.Id == PatsWinter);
            winter.Status = SearchStatus.Draft;
            await draft.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(PatsWinter, 2, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, outcome);
        Assert.False(await context.SearchDepartureAirports.AnyAsync(link => link.SearchMatrixId == PatsWinter));
        Assert.False(await context.SearchRoomFilters.AnyAsync(link => link.SearchMatrixId == PatsWinter));
        Assert.False(await context.SearchRecipients.AnyAsync(link => link.SearchMatrixId == PatsWinter));
    }



    [Theory]
    [InlineData(100)]
    [InlineData(102)]
    public async Task DeleteAsync_when_the_search_is_not_a_Draft_deletes_nothing(int search)
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(Id(search), 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.StatusConflict, outcome);
        Assert.True(await context.SearchMatrices.AnyAsync(row => row.Id == Id(search)));
    }



    [Fact]
    public async Task DeleteAsync_when_the_Draft_has_run_deletes_nothing()
    {
        await using var database = await CreateAsync();
        await using (var seed = database.NewContext())
        {
            AddRun(seed, PatsAutumn);
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var outcome = await new SearchStore(context).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.StatusConflict, outcome);
    }



    [Fact]
    public async Task DeleteAsync_when_a_run_takes_the_Draft_between_the_check_and_the_delete_deletes_nothing()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                AddRun(other, PatsAutumn);
                await other.SaveChangesAsync();
            }
        );

        var outcome = await new SearchStore(overtaken).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None);

        await using var check = database.NewContext();
        Assert.Equal(SearchWriteOutcome.StatusConflict, outcome);
        Assert.True(await check.SearchMatrices.AnyAsync(row => row.Id == PatsAutumn));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_changes_between_the_check_and_the_delete_deletes_nothing()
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
    }



    [Fact]
    public async Task DeleteAsync_when_the_database_refuses_for_another_reason_throws()
    {
        await using var database = await CreateAsync();
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile =>
            {
                await using var other = meanwhile.NewContext();
                other.SearchResorts.Add(new SearchResort { Id = Id(299), SearchMatrixId = PatsAutumn, ResortId = AlphaResort });
                await other.SaveChangesAsync();
            }
        );

        await Assert.ThrowsAsync<DbUpdateException>(() => new SearchStore(overtaken).DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Pat), CancellationToken.None));
    }



    [Fact]
    public async Task DeleteAsync_when_the_search_is_not_seen_not_there_or_changed_deletes_nothing()
    {
        await using var database = await CreateAsync();
        await using var context = database.NewContext();
        var store = new SearchStore(context);

        Assert.Equal(SearchWriteOutcome.NotFound, await store.DeleteAsync(PatsAutumn, 1, Visibility.OnlyOf(Kim), CancellationToken.None));
        Assert.Equal(SearchWriteOutcome.NotFound, await store.DeleteAsync(Id(999), 1, Visibility.EveryOwner, CancellationToken.None));
        Assert.Equal(SearchWriteOutcome.Stale, await store.DeleteAsync(PatsAutumn, 2, Visibility.OnlyOf(Pat), CancellationToken.None));
    }



    private static void AddRun(BarefootDbContext context, Guid searchId)
    {
        context.Runs.Add(new Run { Id = Id(500), Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        context.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Id(501),
                RunId = Id(500),
                SearchMatrixId = searchId,
                FirstCheckIn = new DateOnly(2027, 9, 1),
                LastCheckIn = new DateOnly(2027, 9, 30),
                Stage = SearchRunStage.Exploded,
            }
        );
    }
}
