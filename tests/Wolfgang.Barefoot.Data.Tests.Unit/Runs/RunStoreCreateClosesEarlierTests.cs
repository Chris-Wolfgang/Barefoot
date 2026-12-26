using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store closes a run that was left in progress in the same save that creates the new run:
/// the status and end the closure gives, each search's outcome, and every lease given back
/// (ADR 0019 §6; Barefoot#890). On SQLite.
/// </summary>
public sealed class RunStoreCreateClosesEarlierTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Skipped = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 2, 0, 0, 123, TimeSpan.Zero);

    private static readonly DateTimeOffset Claimed = Now.AddMinutes(10);

    private static readonly DateTimeOffset NextDay = Now.AddDays(1);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task CreateAsync_when_it_closes_an_earlier_run_stores_its_status_end_and_the_outcome_of_each_search()
    {
        await using var database = await SeededAsync();
        var earlier = await CreateCrashedRunAsync(database);

        var id = await CreateAsync(database, NextRun(Closure(earlier)));

        await using var context = database.NewContext();
        var closed = await context.Runs.SingleAsync(run => run.Id == earlier);
        Assert.Equal(RunStatus.Failed, closed.Status);
        Assert.Equal(Claimed, closed.FinishedUtc);
        Assert.Null(closed.AbortReason);
        var outcomes = await context
            .MatrixRuns
            .Where(part => part.RunId == earlier)
            .ToDictionaryAsync(part => part.SearchMatrixId, part => part.Outcome);
        Assert.Equal(RunStatus.Incomplete, outcomes[Mine]);
        Assert.Equal(RunStatus.Failed, outcomes[Theirs]);
        Assert.Equal(RunStatus.Failed, outcomes[Skipped]);
        Assert.Equal(RunStatus.InProgress, (await context.Runs.SingleAsync(run => run.Id == id)).Status);
    }



    [Fact]
    public async Task CreateAsync_when_it_closes_an_earlier_run_gives_every_lease_of_that_run_back()
    {
        await using var database = await SeededAsync();
        var earlier = await CreateCrashedRunAsync(database);

        await CreateAsync(database, NextRun(Closure(earlier)));

        await using var context = database.NewContext();
        var requests = await context.SearchRequests.Where(request => request.RunId == earlier).ToListAsync();
        var flights = await context.FlightSets.SingleAsync(set => set.RunId == earlier);
        Assert.All(requests, request => Assert.Null(request.LeaseExpiresUtc));
        Assert.All(requests, request => Assert.Null(request.LeasedBy));
        Assert.Single(requests, request => request.Attempt is not null);
        Assert.Null(flights.LeaseExpiresUtc);
        Assert.Null(flights.LeasedBy);
        Assert.NotNull(flights.Attempt);
    }



    [Fact]
    public async Task CreateAsync_when_the_earlier_run_in_progress_comes_without_a_closure_throws_and_stores_nothing()
    {
        await using var database = await SeededAsync();
        var earlier = await CreateCrashedRunAsync(database);

        var exception = await Assert.ThrowsAsync<ArgumentException>
        (
            "run",
            () => CreateAsync(database, NextRun(closure: null) with { EarlierRunToClose = earlier })
        );

        Assert.Contains(earlier.ToString(), exception.Message, StringComparison.Ordinal);
        await AssertUnchangedAsync(database, earlier);
    }



    [Fact]
    public async Task CreateAsync_when_the_closure_names_another_run_than_the_one_to_close_throws_and_stores_nothing()
    {
        await using var database = await SeededAsync();
        var earlier = await CreateCrashedRunAsync(database);

        var exception = await Assert.ThrowsAsync<ArgumentException>
        (
            "run",
            () => CreateAsync(database, NextRun(Closure(Id(99))) with { EarlierRunToClose = earlier })
        );

        Assert.Contains(Id(99).ToString(), exception.Message, StringComparison.Ordinal);
        await AssertUnchangedAsync(database, earlier);
    }



    private static async Task AssertUnchangedAsync(TestDatabase database, Guid earlier)
    {
        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync();
        Assert.Equal(earlier, run.Id);
        Assert.Equal(RunStatus.InProgress, run.Status);
        Assert.Null(run.FinishedUtc);
    }



    private static async Task<Guid> CreateAsync(TestDatabase database, NewRun run)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).CreateAsync(run, CancellationToken.None);
    }



    private static RunClosure Closure(Guid run)
    {
        return new RunClosure
        {
            RunId = run,
            Status = RunStatus.Failed,
            FinishedUtc = Claimed,
            Outcomes = new Dictionary<Guid, RunStatus>
            {
                [Mine] = RunStatus.Incomplete,
                [Theirs] = RunStatus.Failed,
                [Skipped] = RunStatus.Failed,
            },
        };
    }



    /// <summary>
    /// The next day's run, closing the run the closure names.
    /// </summary>
    private static NewRun NextRun(RunClosure? closure)
    {
        return new NewRun
        {
            Trigger = "schedule",
            StartedUtc = NextDay,
            EarlierRunToClose = closure?.RunId,
            EarlierRunClosure = closure,
            Searches = [new NewRunSearch(Mine, CheckIn, CheckIn, SkipReason: null)],
            Expansion = Expander.Expand([Expand(Mine, 1)]),
        };
    }



    /// <summary>
    /// A run in which Mine wants two room lookups, Theirs wants the first of them with a flight
    /// set, and Skipped is left out. A worker claimed a lookup and the flight set, then crashed
    /// holding both leases.
    /// </summary>
    private static async Task<Guid> CreateCrashedRunAsync(TestDatabase database)
    {
        var theirs = Expand(Theirs, 1) with { Cabin = Cabin.Business, DepartureAirportIds = [Home] };
        var run = new NewRun
        {
            Trigger = "schedule",
            StartedUtc = Now,
            Searches =
            [
                new NewRunSearch(Mine, CheckIn, CheckIn.AddDays(1), SkipReason: null),
                new NewRunSearch(Theirs, CheckIn, CheckIn, SkipReason: null),
                new NewRunSearch(Skipped, CheckIn, CheckIn, "The check-in window has passed."),
            ],
            Expansion = Expander.Expand([Expand(Mine, 2), theirs]),
        };

        await using var context = database.NewContext();
        var store = new RunStore(context);
        var runId = await store.CreateAsync(run, CancellationToken.None);
        await store.ClaimLookupAsync(new WorkClaim(runId, "worker-1", Claimed, Claimed.AddMinutes(5)), CancellationToken.None);
        await store.ClaimFlightSetAsync(new WorkClaim(runId, "worker-1", Claimed, Claimed.AddMinutes(5)), CancellationToken.None);

        return runId;
    }



    private static SearchToExpand Expand(Guid search, int days)
    {
        return new SearchToExpand
        {
            SearchId = search,
            Resorts = [new ExpandResort(Bay, Gateway)],
            Window = new ResolvedWindow(CheckIn, CheckIn.AddDays(days - 1)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add(Search(Mine, "Mine"));
        seed.SearchMatrices.Add(Search(Theirs, "Theirs"));
        seed.SearchMatrices.Add(Search(Skipped, "Skipped"));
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
