using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store says where the work of a run stands, and ends a run: status, outcome of each
/// search, and every lease given back (Barefoot#80; DESIGN §5). On SQLite.
/// </summary>
public sealed class RunStoreCloseTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Skipped = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task ReadWorkAsync_when_there_is_no_such_run_gives_no_work()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();

        var work = await new RunStore(context).ReadWorkAsync(Id(99), CancellationToken.None);

        Assert.Empty(work.CoveredSearchIds);
        Assert.Empty(work.SkippedSearchIds);
        Assert.Empty(work.Work);
        Assert.Empty(work.Wanted);
    }



    [Fact]
    public async Task ReadWorkAsync_when_a_run_has_work_gives_each_piece_once_and_once_for_each_search_that_wants_it()
    {
        await using var database = await SeededAsync();
        var runId = await CreateRunAsync(database);
        await using (var change = database.NewContext())
        {
            var shared = await change.SearchRequests.SingleAsync(request => request.CheckIn == CheckIn);
            shared.Status = WorkStatus.Failed;
            var flights = await change.FlightSets.SingleAsync();
            flights.Status = WorkStatus.NotAvailable;
            await change.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var work = await new RunStore(context).ReadWorkAsync(runId, CancellationToken.None);

        Assert.Equal([Mine, Theirs], work.CoveredSearchIds);
        Assert.Equal([Skipped], work.SkippedSearchIds);
        Assert.Equal([WorkStatus.Pending, WorkStatus.Failed, WorkStatus.NotAvailable], work.Work.Order());
        Assert.Equal
        (
            [
                new SearchWork(Mine, WorkStatus.Pending),
                new SearchWork(Mine, WorkStatus.Failed),
                new SearchWork(Theirs, WorkStatus.Failed),
                new SearchWork(Theirs, WorkStatus.NotAvailable),
            ],
            work.Wanted.OrderBy(wanted => wanted.SearchId).ThenBy(wanted => wanted.Status)
        );
    }



    [Fact]
    public async Task ReadWorkAsync_when_another_run_has_work_leaves_it_out()
    {
        await using var database = await SeededAsync();
        var first = await CreateRunAsync(database);
        await using (var change = database.NewContext())
        {
            (await change.Runs.SingleAsync()).Status = RunStatus.Failed;
            await change.SaveChangesAsync();
        }

        var second = await CreateRunAsync(database, twoDays: false);
        await using var context = database.NewContext();

        var work = await new RunStore(context).ReadWorkAsync(second, CancellationToken.None);

        Assert.NotEqual(first, second);
        Assert.Equal(2, work.Work.Count);
        Assert.Equal(3, work.Wanted.Count);
    }



    [Fact]
    public async Task CloseAsync_when_the_closure_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("closure", () => store.CloseAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task CloseAsync_when_the_run_is_not_in_the_database_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => store.CloseAsync(Closure(Id(99), RunStatus.Failed), CancellationToken.None)
        );

        Assert.Contains(Id(99).ToString(), exception.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task CloseAsync_when_given_an_ending_stores_the_status_the_reason_and_each_outcome()
    {
        await using var database = await SeededAsync();
        var runId = await CreateRunAsync(database);
        var closure = Closure(runId, RunStatus.Incomplete) with { AbortReason = "The breaker tripped." };

        await CloseAsync(database, closure);

        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync();
        Assert.Equal(RunStatus.Incomplete, run.Status);
        Assert.Equal(Now.AddHours(1), run.FinishedUtc);
        Assert.Equal("The breaker tripped.", run.AbortReason);
        var outcomes = await context.MatrixRuns.ToDictionaryAsync(part => part.SearchMatrixId, part => part.Outcome);
        Assert.Equal(RunStatus.Complete, outcomes[Mine]);
        Assert.Equal(RunStatus.Incomplete, outcomes[Theirs]);
        Assert.Equal(RunStatus.Failed, outcomes[Skipped]);
    }



    [Fact]
    public async Task CloseAsync_when_the_run_was_finished_in_the_ordinary_way_stores_no_reason()
    {
        await using var database = await SeededAsync();
        var runId = await CreateRunAsync(database);

        await CloseAsync(database, Closure(runId, RunStatus.Complete));

        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync();
        Assert.Equal(RunStatus.Complete, run.Status);
        Assert.Null(run.AbortReason);
    }



    [Fact]
    public async Task CloseAsync_when_work_is_still_leased_gives_every_lease_of_that_run_back()
    {
        await using var database = await SeededAsync();
        var runId = await CreateRunAsync(database);
        await using (var claim = database.NewContext())
        {
            var store = new RunStore(claim);
            await store.ClaimLookupAsync(new WorkClaim(runId, "worker-1", Now, Now.AddMinutes(5)), CancellationToken.None);
            await store.ClaimFlightSetAsync(new WorkClaim(runId, "worker-1", Now, Now.AddMinutes(5)), CancellationToken.None);
        }

        await CloseAsync(database, Closure(runId, RunStatus.Incomplete));

        await using var context = database.NewContext();
        var requests = await context.SearchRequests.ToListAsync();
        var flights = await context.FlightSets.SingleAsync();
        Assert.All(requests, request => Assert.Null(request.LeaseExpiresUtc));
        Assert.All(requests, request => Assert.Null(request.LeasedBy));
        Assert.Single(requests, request => request.Attempt is not null);
        Assert.Null(flights.LeaseExpiresUtc);
        Assert.Null(flights.LeasedBy);
        Assert.NotNull(flights.Attempt);
        var last = await new RunStore(context).ReadLastRunAsync(CancellationToken.None);
        Assert.Null(last!.LatestLeaseExpiresUtc);
    }



    private static async Task CloseAsync(TestDatabase database, RunClosure closure)
    {
        await using var context = database.NewContext();

        await new RunStore(context).CloseAsync(closure, CancellationToken.None);
    }



    private static RunClosure Closure(Guid run, RunStatus status)
    {
        return new RunClosure
        {
            RunId = run,
            Status = status,
            FinishedUtc = Now.AddHours(1),
            Outcomes = new Dictionary<Guid, RunStatus>
            {
                [Mine] = RunStatus.Complete,
                [Theirs] = RunStatus.Incomplete,
                [Skipped] = RunStatus.Failed,
            },
        };
    }



    /// <summary>
    /// A run in which Mine wants two room lookups (or one), Theirs wants the first of them with a
    /// flight set, and Skipped is left out.
    /// </summary>
    private static async Task<Guid> CreateRunAsync(TestDatabase database, bool twoDays = true)
    {
        var mine = Expand(Mine, twoDays ? 2 : 1);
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
            Expansion = Expander.Expand([mine, theirs]),
        };

        await using var context = database.NewContext();

        return await new RunStore(context).CreateAsync(run, CancellationToken.None);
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
