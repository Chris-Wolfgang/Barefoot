using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run monitor store names the worker that last claimed work in any run (DESIGN §12, "What is
/// running"; Barefoot#115). On SQLite.
/// </summary>
public sealed class RunMonitorStoreWorkerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 6, 0, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task ReadLastWorkerAsync_when_no_work_was_ever_claimed_answers_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(Run(1, Start, worker: null, build: null, lastClaimUtc: null));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        Assert.Null(await new RunMonitorStore(context).ReadLastWorkerAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastWorkerAsync_when_runs_were_claimed_names_the_worker_of_the_latest_claim()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var seed = database.NewContext())
        {
            seed.Runs.AddRange
            (
                Run(1, Start, "scraper-old", "0.9.0", Start.AddMinutes(5)),
                Run(2, Start.AddDays(1), "scraper-home", "1.2.0", Start.AddDays(1).AddMinutes(40)),
                Run(3, Start.AddDays(2), worker: null, build: null, lastClaimUtc: null),
                Run(4, Start.AddDays(-1), "scraper-early", build: null, Start.AddDays(-1).AddHours(1))
            );
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        Assert.Equal
        (
            new LastWorker("scraper-home", "1.2.0", Start.AddDays(1).AddMinutes(40)),
            await new RunMonitorStore(context).ReadLastWorkerAsync(CancellationToken.None)
        );
    }



    private static Run Run(int number, DateTimeOffset startedUtc, string? worker, string? build, DateTimeOffset? lastClaimUtc)
    {
        return new Run
        {
            Id = new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
            Trigger = "schedule",
            Status = RunStatus.Complete,
            StartedUtc = startedUtc,
            WorkerName = worker,
            WorkerBuildVersion = build,
            LastClaimUtc = lastClaimUtc,
        };
    }
}
