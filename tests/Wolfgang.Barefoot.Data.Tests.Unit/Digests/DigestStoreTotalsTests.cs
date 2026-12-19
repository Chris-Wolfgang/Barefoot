using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// The totals of a search's part of a run are stored on its row, in place of any it had, and the
/// search is read with the version its filters belong to (Barefoot#828). On SQLite.
/// </summary>
public sealed class DigestStoreTotalsTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid SearchId = Id(10);

    private static readonly Guid OtherSearchId = Id(11);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid PartId = Id(50);

    private static readonly Guid OtherPartId = Id(51);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task StoreTotalsAsync_when_the_search_is_part_of_the_run_writes_the_totals_on_its_row_alone()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new DigestStore(context);

            Assert.True(await store.StoreTotalsAsync(RunId, SearchId, new PartTotals(6_142.50m, -87.25m, SearchVersion: 9), CancellationToken.None));
        }

        await using var check = database.NewContext();
        var part = await check.MatrixRuns.SingleAsync(stored => stored.Id == PartId);
        var other = await check.MatrixRuns.SingleAsync(stored => stored.Id == OtherPartId);

        Assert.Equal(6_142.50m, part.CheapestTotalAmount);
        Assert.Equal(-87.25m, part.ChangeAmount);
        Assert.Equal(9, part.TotalsSearchVersion);
        Assert.Null(other.CheapestTotalAmount);
        Assert.Null(other.ChangeAmount);
        Assert.Null(other.TotalsSearchVersion);
    }



    [Fact]
    public async Task StoreTotalsAsync_when_stored_again_keeps_the_latest_totals()
    {
        await using var database = await SeededAsync();

        await using (var context = database.NewContext())
        {
            var store = new DigestStore(context);

            await store.StoreTotalsAsync(RunId, SearchId, new PartTotals(6_142.50m, -87.25m, SearchVersion: 9), CancellationToken.None);
            await store.StoreTotalsAsync(RunId, SearchId, new PartTotals(CheapestTotalAmount: null, ChangeAmount: null, SearchVersion: 10), CancellationToken.None);
        }

        await using var check = database.NewContext();
        var part = await check.MatrixRuns.SingleAsync(stored => stored.Id == PartId);

        Assert.Null(part.CheapestTotalAmount);
        Assert.Null(part.ChangeAmount);
        Assert.Equal(10, part.TotalsSearchVersion);
    }



    [Fact]
    public async Task StoreTotalsAsync_when_the_search_is_not_part_of_the_run_stores_nothing()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.False(await new DigestStore(context).StoreTotalsAsync(Id(41), SearchId, new PartTotals(1m, 1m, 1), CancellationToken.None));
        Assert.All(await context.MatrixRuns.ToListAsync(), part => Assert.Null(part.TotalsSearchVersion));
    }



    [Fact]
    public async Task StoreTotalsAsync_when_the_totals_are_missing_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "totals",
            () => new DigestStore(context).StoreTotalsAsync(RunId, SearchId, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_search_was_changed_gives_its_version_now()
    {
        await using var database = await SeededAsync();

        await using (var edit = database.NewContext())
        {
            var search = await edit.SearchMatrices.SingleAsync(stored => stored.Id == SearchId);
            search.MaxTotalAmount = 9_000m;
            await edit.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var version = await context
            .SearchMatrices
            .Where(stored => stored.Id == SearchId)
            .Select(stored => stored.Version)
            .SingleAsync();
        var read = await new DigestSource(context).ReadSearchAsync(RunId, SearchId, CancellationToken.None);

        Assert.True(version > 1);
        Assert.Equal(version, read!.SearchVersion);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(SearchId, "Winter week"), Search(OtherSearchId, "Spring week"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.AddRange(Part(PartId, SearchId), Part(OtherPartId, OtherSearchId));
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Owner,
            Name = name,
            NormalizedName = SearchMatrix.NormalizeName(name),
            Brand = Brand.Sandals,
            Status = SearchStatus.Active,
            NightCount = 7,
            AdultCount = 2,
            WindowKind = WindowKind.Recurring,
            CreatedUtc = Now,
        };
    }



    private static MatrixRun Part(Guid id, Guid searchId)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = RunId,
            SearchMatrixId = searchId,
            FirstCheckIn = new DateOnly(2027, 1, 9),
            LastCheckIn = new DateOnly(2027, 1, 9),
            Stage = SearchRunStage.Aggregated,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
