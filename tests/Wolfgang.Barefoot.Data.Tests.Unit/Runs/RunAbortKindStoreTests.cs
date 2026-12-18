using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Dashboard;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// What kind of trouble stopped a run is stored with the run, given back to the Dashboard and
/// dropped on a resume (Barefoot#78). On SQLite.
/// </summary>
public sealed class RunAbortKindStoreTests
{
    private static readonly Guid Owner = Guid.Parse("00000000-0000-4000-8000-000000000001");

    private static readonly Guid Search = Guid.Parse("00000000-0000-4000-8000-000000000010");

    private static readonly Guid RunId = Guid.Parse("00000000-0000-4000-8000-000000000040");

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 40, 0, TimeSpan.Zero);



    [Fact]
    public async Task CloseAsync_when_the_closure_names_a_kind_stores_it_with_the_reason()
    {
        await using var database = await SeededAsync(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Started });

        await using (var context = database.NewContext())
        {
            await new RunStore(context).CloseAsync
            (
                new RunClosure
                {
                    RunId = RunId,
                    Status = RunStatus.Failed,
                    FinishedUtc = Started.AddHours(1),
                    AbortReason = "The site answered 429 five times.",
                    AbortKind = AbortKind.SiteBlocked,
                    Outcomes = new Dictionary<Guid, RunStatus> { [Search] = RunStatus.Failed },
                },
                CancellationToken.None
            );
        }

        await using var check = database.NewContext();
        var run = await check.Runs.SingleAsync();
        Assert.Equal(("The site answered 429 five times.", (AbortKind?)AbortKind.SiteBlocked), (run.AbortReason, run.AbortKind));
    }



    [Fact]
    public async Task ReopenAsync_when_the_run_was_stopped_drops_its_kind()
    {
        await using var database = await SeededAsync(Stopped());

        await using (var context = database.NewContext())
        {
            await new RunStore(context).ReopenAsync(RunId, Started.AddDays(2), CancellationToken.None);
        }

        await using var check = database.NewContext();
        Assert.Null((await check.Runs.SingleAsync()).AbortKind);
    }



    [Fact]
    public async Task ReadRecentAsync_when_the_run_was_stopped_gives_its_kind()
    {
        await using var database = await SeededAsync(Stopped());
        await using var context = database.NewContext();

        var recent = await new DashboardStore(context).ReadRecentAsync(Owner, 10, CancellationToken.None);

        Assert.Equal(AbortKind.SiteChanged, Assert.Single(recent).AbortKind);
    }



    private static Run Stopped()
    {
        return new Run
        {
            Id = RunId,
            Trigger = "schedule",
            Status = RunStatus.Failed,
            StartedUtc = Started,
            FinishedUtc = Started.AddHours(1),
            AbortReason = "The room list did not load.",
            AbortKind = AbortKind.SiteChanged,
        };
    }



    private static async Task<TestDatabase> SeededAsync(Run run)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Started });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = Search,
                OwnerId = Owner,
                Name = "Winter week",
                NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Started,
            }
        );
        seed.Runs.Add(run);
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Guid.NewGuid(),
                RunId = RunId,
                SearchMatrixId = Search,
                FirstCheckIn = new DateOnly(2027, 1, 9),
                LastCheckIn = new DateOnly(2027, 2, 9),
                Stage = SearchRunStage.Exploded,
                Outcome = run.Status,
            }
        );
        await seed.SaveChangesAsync();

        return database;
    }
}
