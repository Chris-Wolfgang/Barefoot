using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run monitor store reads the latest timed runs, the runs the search cost preview averages
/// the time of one lookup over: over, finished, and with a lookup or flight set done
/// (Barefoot#812). On SQLite.
/// </summary>
public sealed class RunMonitorStoreTimedTests
{
    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);

    private static readonly Guid LookedUp = Id(90);

    private static readonly Guid Flown = Id(91);

    private static readonly Guid TiedFirst = Id(97);

    private static readonly Guid TiedSecond = Id(98);



    [Fact]
    public async Task ListTimedAsync_when_runs_are_over_gives_the_latest_finished_ones_with_work_done()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);

        var three = await store.ListTimedAsync(3, CancellationToken.None);
        var all = await store.ListTimedAsync(10, CancellationToken.None);

        Assert.Equal([Flown, LookedUp, TiedSecond], three.Select(run => run.Id));
        Assert.Equal([Flown, LookedUp, TiedSecond, TiedFirst], all.Select(run => run.Id));
        Assert.Equal
        (
            new PastRun
            (
                Flown, "schedule", RunStatus.Incomplete, Now.AddDays(1), null, Now.AddDays(1).AddHours(1), 0, null,
                new WorkProgress(0, 1, 0), new WorkProgress(1, 1, 1), 0, 0
            ),
            three[0]
        );
    }



    [Fact]
    public async Task ListTimedAsync_when_the_count_is_below_one_throws()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>
        (
            "count",
            () => new RunMonitorStore(context).ListTimedAsync(0, CancellationToken.None)
        );
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.Airports.Add(Airport(Gateway, "GGG"));
        seed.Airports.Add(Airport(Home, "HHH"));
        seed.Resorts.Add
        (
            new Resort
            {
                Id = Bay,
                Code = "RES1",
                Name = "Example Bay Resort",
                Brand = Brand.Sandals,
                Island = "Example Island",
                GatewayAirportId = Gateway,
                FirstSeenUtc = Now,
            }
        );

        // Timed by a lookup.
        seed.Runs.Add(NewRun(LookedUp, Now, RunStatus.Complete, finished: true));
        seed.SearchRequests.Add(Request(Id(60), LookedUp, WorkStatus.Succeeded));

        // Timed by a flight set alone: its lookup is still pending.
        seed.Runs.Add(NewRun(Flown, Now.AddDays(1), RunStatus.Incomplete, finished: true));
        seed.SearchRequests.Add(Request(Id(61), Flown, WorkStatus.Pending));
        seed.FlightSets.Add(Flights(Id(80), Flown, WorkStatus.Failed));

        // Not timed: in progress, without a finish, or with nothing done.
        seed.Runs.Add(NewRun(Id(92), Now.AddDays(2), RunStatus.InProgress, finished: true));
        seed.SearchRequests.Add(Request(Id(62), Id(92), WorkStatus.Succeeded));
        seed.Runs.Add(NewRun(Id(93), Now.AddDays(3), RunStatus.Failed, finished: false));
        seed.SearchRequests.Add(Request(Id(63), Id(93), WorkStatus.Succeeded));
        seed.Runs.Add(NewRun(Id(94), Now.AddDays(4), RunStatus.Complete, finished: true));
        seed.SearchRequests.Add(Request(Id(64), Id(94), WorkStatus.Pending));
        seed.FlightSets.Add(Flights(Id(81), Id(94), WorkStatus.Pending));
        seed.Runs.Add(NewRun(Id(95), Now.AddDays(5), RunStatus.Failed, finished: true));

        // Timed, started at the same instant: the higher id is the later.
        seed.Runs.Add(NewRun(TiedFirst, Now.AddDays(-1), RunStatus.Complete, finished: true));
        seed.SearchRequests.Add(Request(Id(67), TiedFirst, WorkStatus.Succeeded));
        seed.Runs.Add(NewRun(TiedSecond, Now.AddDays(-1), RunStatus.Complete, finished: true));
        seed.SearchRequests.Add(Request(Id(68), TiedSecond, WorkStatus.Failed));
        await seed.SaveChangesAsync();

        return database;
    }



    private static Run NewRun(Guid id, DateTimeOffset startedUtc, RunStatus status, bool finished)
    {
        return new Run
        {
            Id = id,
            Trigger = "schedule",
            Status = status,
            StartedUtc = startedUtc,
            FinishedUtc = finished ? startedUtc.AddHours(1) : null,
        };
    }



    private static SearchRequest Request(Guid id, Guid runId, WorkStatus status)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = Bay,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            AdultCount = 2,
            RunOrder = 50,
            Status = status,
        };
    }



    private static FlightSet Flights(Guid id, Guid runId, WorkStatus status)
    {
        return new FlightSet
        {
            Id = id,
            RunId = runId,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = CheckIn,
            ReturnDate = CheckIn.AddDays(7),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = status,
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
