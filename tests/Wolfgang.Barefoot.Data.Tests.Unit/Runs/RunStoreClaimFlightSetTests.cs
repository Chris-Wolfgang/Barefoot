using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store leases the next flight set of a run to a worker, and names a resort the flight set
/// serves (ADR 0003; DESIGN §5 and §6). On SQLite.
/// </summary>
public sealed class RunStoreClaimFlightSetTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Search = Id(10);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Cove = Id(21);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid RunId = Id(40);

    private static readonly Guid OtherRunId = Id(41);

    private static readonly Guid Part = Id(50);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly Depart = new(2027, 1, 9);

    private static readonly WorkClaim Claim = new(RunId, "worker-1", Now, Now.AddMinutes(5));



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_claim_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("claim", () => store.ClaimFlightSetAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_run_is_not_in_the_database_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => store.ClaimFlightSetAsync(Claim with { RunId = Id(99) }, CancellationToken.None)
        );

        Assert.Contains(Id(99).ToString(), exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_nothing_waits_returns_null_and_leaves_the_run_unmarked()
    {
        await using var database = await SeededAsync
        (
            Flights(RunId, Depart, WorkStatus.Succeeded),
            Flights(RunId, Depart.AddDays(1), WorkStatus.Failed),
            Flights(RunId, Depart.AddDays(2), WorkStatus.NotAvailable),
            Flights(RunId, Depart.AddDays(3), WorkStatus.Pending, lease: Now.AddTicks(1)),
            Flights(OtherRunId, Depart, WorkStatus.Pending)
        );

        Assert.Null(await ClaimAsync(database, Claim));

        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync(stored => stored.Id == RunId);
        Assert.Null(run.WorkerName);
        Assert.Null(run.LastClaimUtc);
        Assert.All(await context.FlightSets.ToListAsync(), flights => Assert.Null(flights.Attempt));
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_a_flight_set_waits_leases_it_names_a_resort_and_marks_the_run()
    {
        var waiting = Flights(RunId, Depart, WorkStatus.Pending);
        waiting.AdultCount = 1;
        waiting.ChildCount = 2;
        waiting.InfantCount = 1;
        await using var database = await SeededAsync(waiting);
        await ServeAsync(database, waiting.Id, Cove, Bay);

        var claimed = await ClaimAsync(database, Claim);

        await using var context = database.NewContext();
        var stored = await context.FlightSets.SingleAsync();
        Assert.NotNull(claimed);
        Assert.NotEqual(Guid.Empty, claimed.Attempt);
        Assert.Equal
        (
            new ClaimedFlightSet
            (
                waiting.Id,
                claimed.Attempt,
                Now.AddMinutes(5),
                "RES1",
                "HHH",
                "GGG",
                Depart,
                Depart.AddDays(7),
                Cabin.Business,
                1,
                2,
                1
            ),
            claimed
        );
        Assert.Equal(claimed.Attempt, stored.Attempt);
        Assert.Equal("worker-1", stored.LeasedBy);
        Assert.Equal(Now.AddMinutes(5), stored.LeaseExpiresUtc);
        Assert.Equal(WorkStatus.Pending, stored.Status);
        var run = await context.Runs.SingleAsync(row => row.Id == RunId);
        Assert.Equal("worker-1", run.WorkerName);
        Assert.Equal(Now, run.LastClaimUtc);
        Assert.Null((await context.Runs.SingleAsync(row => row.Id == OtherRunId)).WorkerName);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_several_wait_hands_out_the_earliest_departure_then_the_lower_id()
    {
        var later = Flights(RunId, Depart.AddDays(1), WorkStatus.Pending, id: Id(1));
        var greater = Flights(RunId, Depart, WorkStatus.Pending, id: Id(3));
        var lower = Flights(RunId, Depart, WorkStatus.Pending, id: Id(2));
        lower.Cabin = Cabin.Economy;
        await using var database = await SeededAsync(later, greater, lower);
        await ServeAsync(database, later.Id, Bay);
        await ServeAsync(database, greater.Id, Bay);
        await ServeAsync(database, lower.Id, Cove);

        var first = await ClaimAsync(database, Claim);
        var second = await ClaimAsync(database, Claim);
        var third = await ClaimAsync(database, Claim);
        var fourth = await ClaimAsync(database, Claim);

        Assert.Equal([lower.Id, greater.Id, later.Id], [first!.FlightSetId, second!.FlightSetId, third!.FlightSetId]);
        Assert.Equal("RES2", first.ResortCode);
        Assert.Equal("RES1", second.ResortCode);
        Assert.Null(fourth);
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ClaimFlightSetAsync_when_a_lease_has_run_out_hands_the_flight_set_out_again_with_a_new_attempt(int ticksFromNow)
    {
        var earlierAttempt = Guid.NewGuid();
        var expired = Flights(RunId, Depart, WorkStatus.Pending, lease: Now.AddTicks(ticksFromNow));
        expired.Attempt = earlierAttempt;
        expired.LeasedBy = "worker-0";
        expired.ResultSha256 = "3f1c9a7e5b2d4086a1c3e5f708192a3b4c5d6e7f8091a2b3c4d5e6f708192a3b";
        await using var database = await SeededAsync(expired);
        await ServeAsync(database, expired.Id, Bay);

        var claimed = await ClaimAsync(database, Claim);

        await using var context = database.NewContext();
        var stored = await context.FlightSets.SingleAsync();
        Assert.NotNull(claimed);
        Assert.NotEqual(earlierAttempt, claimed.Attempt);
        Assert.Equal(claimed.Attempt, stored.Attempt);
        Assert.Equal("worker-1", stored.LeasedBy);
        Assert.Equal(Now.AddMinutes(5), stored.LeaseExpiresUtc);
        Assert.Null(stored.ResultSha256);
    }



    [Fact]
    public async Task ClaimFlightSetAsync_when_the_flight_set_serves_no_lookup_throws_and_leases_nothing()
    {
        var orphan = Flights(RunId, Depart, WorkStatus.Pending);
        await using var database = await SeededAsync(orphan);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => ClaimAsync(database, Claim));

        Assert.Contains(orphan.Id.ToString(), exception.Message, StringComparison.Ordinal);
        await using var context = database.NewContext();
        Assert.Null((await context.FlightSets.SingleAsync()).Attempt);
        Assert.Null((await context.Runs.SingleAsync(row => row.Id == RunId)).WorkerName);
    }



    private static async Task<ClaimedFlightSet?> ClaimAsync(TestDatabase database, WorkClaim claim)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).ClaimFlightSetAsync(claim, CancellationToken.None);
    }



    /// <summary>
    /// Makes the flight set serve one room lookup at each of the resorts given.
    /// </summary>
    private static async Task ServeAsync(TestDatabase database, Guid flightSetId, params Guid[] resorts)
    {
        await using var seed = database.NewContext();

        foreach (var resort in resorts)
        {
            var request = new SearchRequest
            {
                Id = Guid.NewGuid(),
                RunId = RunId,
                ResortId = resort,
                CheckIn = Depart.AddDays(await seed.SearchRequests.CountAsync() + seed.SearchRequests.Local.Count),
                CheckOut = Depart.AddDays(60),
                AdultCount = 2,
                RunOrder = 50,
                Status = WorkStatus.Pending,
            };
            var item = new SearchItem { Id = Guid.NewGuid(), MatrixRunId = Part, SearchRequestId = request.Id, Cabin = Cabin.Business };

            seed.SearchRequests.Add(request);
            seed.SearchItems.Add(item);
            seed.SearchItemFlightSets.Add(new SearchItemFlightSet { Id = Guid.NewGuid(), SearchItemId = item.Id, FlightSetId = flightSetId });
        }

        await seed.SaveChangesAsync();
    }



    private static async Task<TestDatabase> SeededAsync(params FlightSet[] flightSets)
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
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
                CreatedUtc = Now,
            }
        );
        seed.Airports.Add(Airport(Gateway, "GGG"));
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Resorts.Add(Resort(Bay, "RES1"));
        seed.Resorts.Add(Resort(Cove, "RES2"));
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.Runs.Add(new Run { Id = OtherRunId, Trigger = "schedule", Status = RunStatus.Failed, StartedUtc = Now.AddDays(-3) });
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Part,
                RunId = RunId,
                SearchMatrixId = Search,
                FirstCheckIn = Depart,
                LastCheckIn = Depart.AddDays(30),
                Stage = SearchRunStage.Exploded,
            }
        );
        seed.FlightSets.AddRange(flightSets);
        await seed.SaveChangesAsync();

        return database;
    }



    private static FlightSet Flights
    (
        Guid run,
        DateOnly depart,
        WorkStatus status,
        DateTimeOffset? lease = null,
        Guid? id = null
    )
    {
        return new FlightSet
        {
            Id = id ?? Guid.NewGuid(),
            RunId = run,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = depart,
            ReturnDate = depart.AddDays(7),
            Cabin = Cabin.Business,
            AdultCount = 2,
            Status = status,
            LeaseExpiresUtc = lease,
        };
    }



    private static Resort Resort(Guid id, string code)
    {
        return new Resort
        {
            Id = id,
            Code = code,
            Name = "Example Bay Resort",
            Brand = Brand.Sandals,
            Island = "Example Island",
            GatewayAirportId = Gateway,
            FirstSeenUtc = Now,
        };
    }



    private static Airport Airport(Guid id, string code)
    {
        return new Airport
        {
            Id = id,
            Code = code,
            Name = "Example International",
            City = "Example City",
            Country = "Exampleland",
            FirstSeenUtc = Now,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
