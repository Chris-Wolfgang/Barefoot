using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Catalog;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Catalog;

/// <summary>
/// The reference-data store says when the reference data was last refreshed from the booking
/// site (DESIGN §7). On SQLite.
/// </summary>
public sealed class ReferenceDataStoreStatusTests
{
    private static readonly DateTimeOffset Monday = new(2026, 11, 2, 6, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task ReadLastRefreshAsync_when_no_snapshot_was_ever_applied_gives_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Null(await new ReferenceDataStore(context).ReadLastRefreshAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastRefreshAsync_when_snapshots_were_applied_gives_the_latest_of_either_kind()
    {
        await using var database = await SeededAsync
        (
            Refresh(1, CatalogKind.Airports, Monday, refusal: null),
            Refresh(2, CatalogKind.Resorts, Monday.AddDays(2), refusal: null),
            Refresh(3, CatalogKind.Airports, Monday.AddDays(1), refusal: null)
        );
        await using var context = database.NewContext();

        Assert.Equal(Monday.AddDays(2), await new ReferenceDataStore(context).ReadLastRefreshAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastRefreshAsync_when_the_latest_snapshot_was_refused_gives_the_one_before()
    {
        await using var database = await SeededAsync
        (
            Refresh(1, CatalogKind.Resorts, Monday, refusal: null),
            Refresh(2, CatalogKind.Resorts, Monday.AddDays(1), refusal: "Too many resorts would go offline.")
        );
        await using var context = database.NewContext();

        Assert.Equal(Monday, await new ReferenceDataStore(context).ReadLastRefreshAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastRefreshAsync_when_every_snapshot_was_refused_gives_nothing()
    {
        await using var database = await SeededAsync(Refresh(1, CatalogKind.Resorts, Monday, refusal: "The snapshot was empty."));
        await using var context = database.NewContext();

        Assert.Null(await new ReferenceDataStore(context).ReadLastRefreshAsync(CancellationToken.None));
    }



    private static async Task<TestDatabase> SeededAsync(params CatalogRefresh[] refreshes)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.CatalogRefreshes.AddRange(refreshes);
        await seed.SaveChangesAsync();

        return database;
    }



    private static CatalogRefresh Refresh
    (
        int id,
        CatalogKind kind,
        DateTimeOffset receivedUtc,
        string? refusal
    )
    {
        return new CatalogRefresh
        {
            Id = new Guid(id, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            Kind = kind,
            ReceivedUtc = receivedUtc,
            RefusalReason = refusal,
        };
    }
}
