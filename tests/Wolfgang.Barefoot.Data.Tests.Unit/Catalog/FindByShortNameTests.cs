using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.Data.Searches;
using static Wolfgang.Barefoot.Data.Tests.Unit.Searches.SearchSeed;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// Text that only a resort's short name holds still finds the resort, and the searches that name
/// it (DESIGN §7). On SQLite.
/// </summary>
public sealed class FindByShortNameTests
{
    [Fact]
    public async Task ListResortsAsync_when_only_the_short_name_holds_the_text_finds_the_resort()
    {
        await using var database = await SunriseAsync();
        await using var context = database.NewContext();

        var page = await new ReferenceDataStore(context).ListResortsAsync
        (
            find: "sunrise",
            new PageQuery(ReferenceLists.ByCode, 25, Cursor: null),
            withSearchCounts: false,
            CancellationToken.None
        );

        Assert.Equal(["AAR"], page.Items.Select(resort => resort.Code));
    }



    [Fact]
    public async Task SearchStore_ListAsync_when_only_a_resorts_short_name_holds_the_text_finds_its_searches()
    {
        await using var database = await SunriseAsync();
        await using var context = database.NewContext();

        var page = await new SearchStore(context).ListAsync
        (
            Visibility.EveryOwner,
            new SearchFilter(Find: "sunrise"),
            Query(),
            CancellationToken.None
        );

        Assert.Equal([PatsWinter], page.Items.Select(search => search.Id));
    }



    /// <summary>The search seed, with the Alpha resort's short name changed to one no other column holds.</summary>
    private static async Task<TestDatabase> SunriseAsync()
    {
        var database = await CreateAsync();

        await using var change = database.NewContext();
        var alpha = await change.Resorts.SingleAsync(resort => resort.Id == AlphaResort);
        alpha.ShortName = "Sunrise";
        await change.SaveChangesAsync();

        return database;
    }
}
