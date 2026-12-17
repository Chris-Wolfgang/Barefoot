using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Searches;

/// <summary>
/// A name the owner has already is refused before anything is saved: the unique index on
/// search_matrix (owner_id, normalized_name) only answers a race between two saves. On SQLite.
/// </summary>
public sealed class SearchStoreNameCheckTests
{
    [Fact]
    public async Task AddAsync_when_the_owner_has_the_name_already_tries_no_save()
    {
        await using var database = await CreateAsync();
        var saveTried = false;
        await using var context = database.NewContextThatIsOvertaken(_ => MarkAsync(() => saveTried = true));

        var written = await new SearchStore(context).AddAsync(new NewSearch(Pat, Definition("Winter trip"), Now), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NameTaken), written);
        Assert.False(saveTried);
    }



    [Fact]
    public async Task UpdateAsync_when_another_search_of_the_owner_has_the_name_tries_no_save()
    {
        await using var database = await CreateAsync();
        var saveTried = false;
        await using var context = database.NewContextThatIsOvertaken(_ => MarkAsync(() => saveTried = true));

        var written = await new SearchStore(context).UpdateAsync(PatsWinter, 1, Definition("Spring"), Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(new SearchWrite(SearchWriteOutcome.NameTaken), written);
        Assert.False(saveTried);
    }



    [Fact]
    public async Task AddAsync_when_the_name_is_free_tries_the_save()
    {
        await using var database = await CreateAsync();
        var saveTried = false;
        await using var context = database.NewContextThatIsOvertaken(_ => MarkAsync(() => saveTried = true));

        var written = await new SearchStore(context).AddAsync(new NewSearch(Pat, Definition("Autumn"), Now), CancellationToken.None);

        Assert.Equal(SearchWriteOutcome.Stored, written.Outcome);
        Assert.True(saveTried);
    }



    private static Task MarkAsync(Action mark)
    {
        mark();

        return Task.CompletedTask;
    }



    /// <summary>A definition that names no rows, so only its name can refuse it.</summary>
    private static SearchDefinition Definition(string name)
    {
        return new SearchDefinition
        {
            Name = name,
            Brand = Brand.Beaches,
            ResortIds = [AlphaResort],
            NightCount = 5,
            AdultCount = 2,
            WindowKind = WindowKind.OneTime,
            FirstCheckIn = new DateOnly(2027, 6, 1),
            LastCheckIn = new DateOnly(2027, 6, 30),
            RunOrder = 25,
        };
    }
}
