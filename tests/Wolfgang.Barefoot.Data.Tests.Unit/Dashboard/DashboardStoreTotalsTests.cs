using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Dashboard;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Dashboard;

/// <summary>
/// The Dashboard store reads each part of a run with the totals stored for it while the search keeps
/// the version they were worked out under, for the Recent results and the searches list alike
/// (Barefoot#828). On SQLite.
/// </summary>
public sealed class DashboardStoreTotalsTests
{
    private static readonly Guid Pat = Id(1);

    private static readonly Guid Stored = Id(10);

    private static readonly Guid Bare = Id(11);

    private static readonly Guid Edited = Id(12);

    private static readonly Guid RunId = Id(30);

    private static readonly Guid StoredPart = Id(40);

    private static readonly Guid BarePart = Id(41);

    private static readonly Guid EditedPart = Id(42);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadLatestAsync_when_totals_are_stored_gives_them_while_the_search_is_unchanged()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var version = await VersionOfAsync(context, Stored);

        var latest = await new DashboardStore(context).ReadLatestAsync([Stored, Bare, Edited], CancellationToken.None);

        Assert.Equal(new PartTotals(6_142.50m, -87.25m, version), latest.Single(facts => facts.SearchId == Stored).Totals);
        Assert.Null(latest.Single(facts => facts.SearchId == Bare).Totals);
        Assert.Null(latest.Single(facts => facts.SearchId == Edited).Totals);
    }



    [Fact]
    public async Task ReadRecentAsync_when_totals_are_stored_gives_them_while_the_search_is_unchanged()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var version = await VersionOfAsync(context, Stored);

        var recent = await new DashboardStore(context).ReadRecentAsync(Pat, runCount: 1, CancellationToken.None);

        Assert.Equal(new PartTotals(6_142.50m, -87.25m, version), recent.Single(facts => facts.SearchId == Stored).Totals);
        Assert.Null(recent.Single(facts => facts.SearchId == Bare).Totals);
        Assert.Null(recent.Single(facts => facts.SearchId == Edited).Totals);
    }



    private static Task<long> VersionOfAsync(BarefootDbContext context, Guid searchId)
    {
        return context
            .SearchMatrices
            .Where(search => search.Id == searchId)
            .Select(search => search.Version)
            .SingleAsync();
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Pat, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.AddRange(Search(Stored, "Winter week"), Search(Bare, "Spring week"), Search(Edited, "Summer week"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.Complete, StartedUtc = Now });
        seed.MatrixRuns.AddRange(Part(StoredPart, Stored), Part(BarePart, Bare), Part(EditedPart, Edited));
        await seed.SaveChangesAsync();

        // Totals worked out under each search's version as it is now; then one search is changed.
        foreach (var searchId in new[] { Stored, Edited })
        {
            var version = await VersionOfAsync(seed, searchId);

            await seed
                .MatrixRuns
                .Where(part => part.SearchMatrixId == searchId)
                .ExecuteUpdateAsync
                (
                    rows => rows
                        .SetProperty(part => part.CheapestTotalAmount, 6_142.50m)
                        .SetProperty(part => part.ChangeAmount, -87.25m)
                        .SetProperty(part => part.TotalsSearchVersion, version)
                );
        }

        var edited = await seed.SearchMatrices.SingleAsync(search => search.Id == Edited);
        edited.MaxTotalAmount = 9_000m;
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchMatrix Search(Guid id, string name)
    {
        return new SearchMatrix
        {
            Id = id,
            OwnerId = Pat,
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
            FirstCheckIn = new DateOnly(2027, 2, 6),
            LastCheckIn = new DateOnly(2027, 2, 6),
            Stage = SearchRunStage.Aggregated,
            Outcome = RunStatus.Complete,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
