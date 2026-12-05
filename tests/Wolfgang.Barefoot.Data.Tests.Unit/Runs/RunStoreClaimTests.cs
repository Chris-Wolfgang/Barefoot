using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store leases the next room lookup of a run to a worker: the highest run order first,
/// and never one that somebody still holds (ADR 0003; DESIGN §5). On SQLite.
/// </summary>
public sealed class RunStoreClaimTests
{
    private static readonly Guid Bay = Id(20);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);

    private static readonly WorkClaim Claim = new(RunId, "worker-1", Now, Now.AddMinutes(5));



    [Fact]
    public async Task ReadStatusAsync_when_there_is_no_such_run_returns_null()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        Assert.Null(await new RunStore(context).ReadStatusAsync(Id(99), CancellationToken.None));
    }



    [Fact]
    public async Task ReadStatusAsync_when_the_run_exists_gives_where_it_stands()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        Assert.Equal(RunStatus.InProgress, await store.ReadStatusAsync(RunId, CancellationToken.None));
        Assert.Equal(RunStatus.Failed, await store.ReadStatusAsync(OtherRunId, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_claim_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => store.ClaimLookupAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_the_run_is_not_in_the_database_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => store.ClaimLookupAsync(Claim with { RunId = Id(99) }, CancellationToken.None)
        );

        Assert.Contains(Id(99).ToString(), exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_nothing_waits_returns_null_and_leaves_the_run_unmarked()
    {
        await using var database = await SeededAsync
        (
            Request(RunId, CheckIn, WorkStatus.Succeeded),
            Request(RunId, CheckIn.AddDays(1), WorkStatus.Failed),
            Request(RunId, CheckIn.AddDays(2), WorkStatus.NotAvailable),
            Request(OtherRunId, CheckIn, WorkStatus.Pending)
        );

        Assert.Null(await ClaimAsync(database, Claim));

        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync(stored => stored.Id == RunId);
        Assert.Null(run.WorkerName);
        Assert.Null(run.LastClaimUtc);
        Assert.All(await context.SearchRequests.ToListAsync(), request => Assert.Null(request.Attempt));
    }



    [Fact]
    public async Task ClaimLookupAsync_when_a_lookup_waits_leases_it_and_marks_the_run()
    {
        var waiting = Request(RunId, CheckIn, WorkStatus.Pending);
        waiting.AdultCount = 1;
        waiting.ChildCount = 2;
        waiting.InfantCount = 1;
        await using var database = await SeededAsync(waiting);

        var claimed = await ClaimAsync(database, Claim);

        await using var context = database.NewContext();
        var stored = await context.SearchRequests.SingleAsync();
        Assert.NotNull(claimed);
        Assert.NotEqual(Guid.Empty, claimed.Attempt);
        Assert.Equal
        (
            new ClaimedLookup(waiting.Id, claimed.Attempt, Now.AddMinutes(5), "RES1", CheckIn, CheckIn.AddDays(7), 1, 2, 1),
            claimed
        );
        Assert.Equal(claimed.Attempt, stored.Attempt);
        Assert.Equal(1, stored.AttemptCount);
        Assert.Equal("worker-1", stored.LeasedBy);
        Assert.Equal(Now.AddMinutes(5), stored.LeaseExpiresUtc);
        Assert.Equal(WorkStatus.Pending, stored.Status);
        var run = await context.Runs.SingleAsync(row => row.Id == RunId);
        Assert.Equal("worker-1", run.WorkerName);
        Assert.Equal(Now, run.LastClaimUtc);
        Assert.Null((await context.Runs.SingleAsync(row => row.Id == OtherRunId)).WorkerName);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_lookups_differ_in_run_order_hands_out_the_highest_first()
    {
        var low = Request(RunId, CheckIn, WorkStatus.Pending, runOrder: 25);
        var high = Request(RunId, CheckIn.AddDays(3), WorkStatus.Pending, runOrder: 75);
        await using var database = await SeededAsync(low, high);

        var first = await ClaimAsync(database, Claim);
        var second = await ClaimAsync(database, Claim);
        var third = await ClaimAsync(database, Claim);

        Assert.Equal(high.Id, first!.RequestId);
        Assert.Equal(low.Id, second!.RequestId);
        Assert.Null(third);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_lookups_have_the_same_run_order_hands_out_the_earliest_check_in_then_the_lower_id()
    {
        var later = Request(RunId, CheckIn.AddDays(1), WorkStatus.Pending, id: Id(1));
        var greater = Request(RunId, CheckIn, WorkStatus.Pending, id: Id(3));
        var lower = Request(RunId, CheckIn, WorkStatus.Pending, id: Id(2));
        lower.AdultCount = 1;
        await using var database = await SeededAsync(later, greater, lower);

        var first = await ClaimAsync(database, Claim);
        var second = await ClaimAsync(database, Claim);
        var third = await ClaimAsync(database, Claim);

        Assert.Equal([lower.Id, greater.Id, later.Id], [first!.RequestId, second!.RequestId, third!.RequestId]);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_somebody_still_holds_a_lookup_does_not_hand_it_out()
    {
        var held = Request(RunId, CheckIn, WorkStatus.Pending, lease: Now.AddTicks(1));
        await using var database = await SeededAsync(held);

        Assert.Null(await ClaimAsync(database, Claim));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ClaimLookupAsync_when_a_lease_has_run_out_hands_the_lookup_out_again_with_a_new_attempt(int ticksFromNow)
    {
        var earlierAttempt = Guid.NewGuid();
        var expired = Request(RunId, CheckIn, WorkStatus.Pending, lease: Now.AddTicks(ticksFromNow));
        expired.Attempt = earlierAttempt;
        expired.AttemptCount = 1;
        expired.LeasedBy = "worker-0";
        expired.ResultSha256 = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";
        await using var database = await SeededAsync(expired);

        var claimed = await ClaimAsync(database, Claim);

        await using var context = database.NewContext();
        var stored = await context.SearchRequests.SingleAsync();
        Assert.NotNull(claimed);
        Assert.NotEqual(earlierAttempt, claimed.Attempt);
        Assert.Equal(claimed.Attempt, stored.Attempt);
        Assert.Equal(2, stored.AttemptCount);
        Assert.Equal("worker-1", stored.LeasedBy);
        Assert.Equal(Now.AddMinutes(5), stored.LeaseExpiresUtc);
        Assert.Null(stored.ResultSha256);
    }



    [Fact]
    public async Task ClaimLookupAsync_when_another_worker_takes_the_lookup_first_claims_the_next_one_that_waits()
    {
        var first = Request(RunId, CheckIn, WorkStatus.Pending);
        var second = Request(RunId, CheckIn.AddDays(1), WorkStatus.Pending);
        await using var database = await SeededAsync(first, second);
        ClaimedLookup? taken = null;
        await using var overtaken = database.NewContextThatIsOvertaken
        (
            async meanwhile => taken = await ClaimAsync(meanwhile, Claim with { Worker = "worker-2" })
        );

        var claimed = await new RunStore(overtaken).ClaimLookupAsync(Claim, CancellationToken.None);

        await using var context = database.NewContext();
        Assert.Equal(first.Id, taken?.RequestId);
        Assert.Equal(second.Id, claimed?.RequestId);
        Assert.Equal("worker-2", (await context.SearchRequests.SingleAsync(request => request.Id == first.Id)).LeasedBy);
        Assert.Equal("worker-1", (await context.SearchRequests.SingleAsync(request => request.Id == second.Id)).LeasedBy);
    }



    private static async Task<ClaimedLookup?> ClaimAsync(TestDatabase database, WorkClaim claim)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).ClaimLookupAsync(claim, CancellationToken.None);
    }



    private static async Task<TestDatabase> SeededAsync(params SearchRequest[] requests)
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
                FirstSeenUtc = Now,
            }
        );
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.Runs.Add(new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Failed, StartedUtc = Now.AddDays(-3) });
        seed.SearchRequests.AddRange(requests);
        await seed.SaveChangesAsync();

        return database;
    }



    private static SearchRequest Request
    (
        Guid run,
        DateOnly checkIn,
        WorkStatus status,
        int runOrder = 50,
        DateTimeOffset? lease = null,
        Guid? id = null
    )
    {
        return new SearchRequest
        {
            Id = id ?? Guid.NewGuid(),
            RunId = run,
            ResortId = Bay,
            CheckIn = checkIn,
            CheckOut = checkIn.AddDays(7),
            AdultCount = 2,
            RunOrder = runOrder,
            Status = status,
            LeaseExpiresUtc = lease,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
