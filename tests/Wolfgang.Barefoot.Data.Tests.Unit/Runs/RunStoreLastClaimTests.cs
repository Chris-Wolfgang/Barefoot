using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The last run, as starting and resuming read it, says when it was last claimed: storing a result
/// gives the lease back, and the claim is then the only sign of the worker (ADR 0020;
/// Barefoot#424). On SQLite.
/// </summary>
public sealed class RunStoreLastClaimTests
{
    private static readonly Guid Bay = new(20, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly Guid RunId = new(40, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static readonly DateTimeOffset Now = new(2026, 12, 19, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadLastRunAsync_when_a_result_was_stored_after_the_claim_gives_no_lease_and_the_claim_time()
    {
        await using var database = await SeededAsync();
        await using (var context = database.NewContext())
        {
            var store = new RunStore(context);
            var claimed = await store.ClaimLookupAsync(new WorkClaim(RunId, "worker-1", Now, Now.AddMinutes(5)), CancellationToken.None);
            var isStored = await store.StoreRoomsAsync
            (
                new RoomsToStore
                {
                    RunId = RunId,
                    RequestId = claimed!.RequestId,
                    Attempt = claimed.Attempt,
                    Status = WorkStatus.Failed,
                    ResultSha256 = new string('a', 64),
                    CapturedUtc = Now.AddMinutes(1),
                    Note = "The page timed out.",
                },
                CancellationToken.None
            );
            Assert.True(isStored);
        }

        await using var reader = database.NewContext();

        var last = await new RunStore(reader).ReadLastRunAsync(CancellationToken.None);

        Assert.Equal(new RunState(RunId, RunStatus.InProgress, LatestLeaseExpiresUtc: null, Now), last);
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay Resort",
                Brand = Brand.Sandals,
                Island = "Example Island",
                FirstSeenUtc = Now.AddDays(-1),
            }
        );
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now.AddMinutes(-1) });
        seed.SearchRequests.Add
        (
            new SearchRequest
            {
                Id = Guid.NewGuid(),
                RunId = RunId,
                ResortId = Bay,
                CheckIn = CheckIn,
                CheckOut = CheckIn.AddDays(7),
                AdultCount = 2,
                RunOrder = 50,
                Status = WorkStatus.Pending,
            }
        );
        await seed.SaveChangesAsync();

        return database;
    }
}
