using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run store creates a run with its whole work list in one save, and closes the run before it
/// (DESIGN §5; ADR 0019 §6). On SQLite.
/// </summary>
public sealed class RunStoreCreateTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid Mine = Id(10);

    private static readonly Guid Theirs = Id(11);

    private static readonly Guid Skipped = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly Guid Earlier = Id(40);

    private static readonly DateTimeOffset Instant = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);



    [Fact]
    public async Task CreateAsync_when_the_run_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("run", () => store.CreateAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task CreateAsync_when_given_a_run_stores_it_in_progress()
    {
        await using var database = await SeededAsync();

        var id = await CreateAsync(database, NewRun([Expand(Mine)]));

        await using var context = database.NewContext();
        var run = await context.Runs.SingleAsync();
        Assert.Equal(id, run.Id);
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal("schedule", run.Trigger);
        Assert.Equal(RunStatus.InProgress, run.Status);
        Assert.Equal(Instant, run.StartedUtc);
        Assert.Null(run.FinishedUtc);
        Assert.Null(run.WorkerName);
    }



    [Fact]
    public async Task CreateAsync_when_given_searches_stores_one_part_for_each()
    {
        await using var database = await SeededAsync();
        var run = NewRun([Expand(Mine)]) with
        {
            Searches =
            [
                new NewRunSearch(Mine, CheckIn, CheckIn.AddDays(1), SkipReason: null),
                new NewRunSearch(Skipped, CheckIn.AddDays(-90), CheckIn.AddDays(-80), "The check-in window has passed."),
            ],
        };

        var id = await CreateAsync(database, run);

        await using var context = database.NewContext();
        var parts = await context
            .MatrixRuns
            .OrderBy(part => part.SearchMatrixId)
            .ToListAsync();
        Assert.Equal([Mine, Skipped], parts.Select(part => part.SearchMatrixId));
        Assert.All(parts, part => Assert.Equal(id, part.RunId));
        Assert.All(parts, part => Assert.Equal(SearchRunStage.Exploded, part.Stage));
        Assert.All(parts, part => Assert.Equal(RunStatus.InProgress, part.Outcome));
        Assert.Equal(CheckIn, parts[0].FirstCheckIn);
        Assert.Equal(CheckIn.AddDays(1), parts[0].LastCheckIn);
        Assert.Null(parts[0].SkipReason);
        Assert.Equal(CheckIn.AddDays(-90), parts[1].FirstCheckIn);
        Assert.Equal(CheckIn.AddDays(-80), parts[1].LastCheckIn);
        Assert.Equal("The check-in window has passed.", parts[1].SkipReason);
        Assert.Empty(await context.SearchItems.Where(item => item.MatrixRunId == parts[1].Id).ToListAsync());
    }



    [Fact]
    public async Task CreateAsync_when_given_lookups_stores_each_waiting_and_not_leased()
    {
        await using var database = await SeededAsync();
        var search = Expand(Mine) with { AdultCount = 1, ChildCount = 2, InfantCount = 1, NightCount = 5, RunOrder = 75 };

        var id = await CreateAsync(database, NewRun([search]));

        await using var context = database.NewContext();
        var requests = await context
            .SearchRequests
            .OrderBy(request => request.CheckIn)
            .ToListAsync();
        Assert.Equal([CheckIn, CheckIn.AddDays(1)], requests.Select(request => request.CheckIn));
        var first = requests[0];
        Assert.Equal(id, first.RunId);
        Assert.Equal(Bay, first.ResortId);
        Assert.Equal(CheckIn.AddDays(5), first.CheckOut);
        Assert.Equal(1, first.AdultCount);
        Assert.Equal(2, first.ChildCount);
        Assert.Equal(1, first.InfantCount);
        Assert.Equal(75, first.RunOrder);
        Assert.Equal(WorkStatus.Pending, first.Status);
        Assert.Equal(0, first.AttemptCount);
        Assert.Null(first.LeasedBy);
        Assert.Null(first.LeaseExpiresUtc);
        Assert.Null(first.Attempt);
        Assert.Null(first.ResultSha256);
        Assert.Null(first.CapturedUtc);
    }



    [Fact]
    public async Task CreateAsync_when_two_searches_want_the_same_lookup_stores_it_once_and_links_both()
    {
        await using var database = await SeededAsync();
        var run = NewRun([Expand(Mine, days: 1), Expand(Theirs, days: 1)]);

        await CreateAsync(database, run);

        await using var context = database.NewContext();
        var request = await context.SearchRequests.SingleAsync();
        var parts = await context.MatrixRuns.ToDictionaryAsync(part => part.Id, part => part.SearchMatrixId);
        var items = await context.SearchItems.ToListAsync();
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.Equal(request.Id, item.SearchRequestId));
        Assert.All(items, item => Assert.Null(item.Cabin));
        Assert.Equal([Mine, Theirs], items.Select(item => parts[item.MatrixRunId]).Order());
        Assert.Empty(await context.FlightSets.ToListAsync());
        Assert.Empty(await context.SearchItemFlightSets.ToListAsync());
    }



    [Fact]
    public async Task CreateAsync_when_a_search_includes_flights_stores_each_flight_set_waiting_and_links_it()
    {
        await using var database = await SeededAsync();
        var search = Expand(Mine, days: 1) with
        {
            Cabin = Cabin.Business,
            DepartureAirportIds = [Home],
            AdultCount = 1,
            ChildCount = 2,
            InfantCount = 1,
        };

        var id = await CreateAsync(database, NewRun([search]));

        await using var context = database.NewContext();
        var flights = await context.FlightSets.SingleAsync();
        Assert.Equal(id, flights.RunId);
        Assert.Equal(Home, flights.OriginAirportId);
        Assert.Equal(Gateway, flights.GatewayAirportId);
        Assert.Equal(CheckIn, flights.DepartDate);
        Assert.Equal(CheckIn.AddDays(7), flights.ReturnDate);
        Assert.Equal(Cabin.Business, flights.Cabin);
        Assert.Equal(1, flights.AdultCount);
        Assert.Equal(2, flights.ChildCount);
        Assert.Equal(1, flights.InfantCount);
        Assert.Equal(WorkStatus.Pending, flights.Status);
        Assert.Null(flights.LeasedBy);
        Assert.Null(flights.LeaseExpiresUtc);
        Assert.Null(flights.Attempt);
        var item = await context.SearchItems.SingleAsync();
        Assert.Equal(Cabin.Business, item.Cabin);
        var link = await context.SearchItemFlightSets.SingleAsync();
        Assert.Equal(item.Id, link.SearchItemId);
        Assert.Equal(flights.Id, link.FlightSetId);
    }



    [Fact]
    public async Task CreateAsync_when_it_names_an_earlier_run_in_progress_closes_it_as_failed()
    {
        await using var database = await SeededAsync();
        await AddRunAsync(database, RunStatus.InProgress, finished: null);
        var closure = new RunClosure
        {
            RunId = Earlier,
            Status = RunStatus.Failed,
            FinishedUtc = Instant.AddDays(3),
            Outcomes = new Dictionary<Guid, RunStatus>(),
        };
        var run = NewRun([Expand(Mine)]) with { EarlierRunToClose = Earlier, EarlierRunClosure = closure, StartedUtc = Instant.AddDays(3) };

        var id = await CreateAsync(database, run);

        await using var context = database.NewContext();
        var earlier = await context.Runs.SingleAsync(stored => stored.Id == Earlier);
        Assert.Equal(RunStatus.Failed, earlier.Status);
        Assert.Equal(Instant.AddDays(3), earlier.FinishedUtc);
        Assert.Equal(RunStatus.InProgress, (await context.Runs.SingleAsync(stored => stored.Id == id)).Status);
    }



    [Theory]
    [InlineData(RunStatus.Complete)]
    [InlineData(RunStatus.Incomplete)]
    [InlineData(RunStatus.Failed)]
    public async Task CreateAsync_when_the_earlier_run_it_names_is_finished_leaves_it_as_it_is(RunStatus status)
    {
        await using var database = await SeededAsync();
        await AddRunAsync(database, status, Instant.AddHours(1));
        var run = NewRun([Expand(Mine)]) with { EarlierRunToClose = Earlier, StartedUtc = Instant.AddDays(3) };

        await CreateAsync(database, run);

        await using var context = database.NewContext();
        var earlier = await context.Runs.SingleAsync(stored => stored.Id == Earlier);
        Assert.Equal(status, earlier.Status);
        Assert.Equal(Instant.AddHours(1), earlier.FinishedUtc);
        Assert.Equal(2, await context.Runs.CountAsync());
    }



    [Fact]
    public async Task CreateAsync_when_the_earlier_run_it_names_does_not_exist_throws_and_stores_nothing()
    {
        await using var database = await SeededAsync();
        var run = NewRun([Expand(Mine)]) with { EarlierRunToClose = Earlier };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => CreateAsync(database, run));

        Assert.Contains(Earlier.ToString(), exception.Message, StringComparison.Ordinal);
        await using var context = database.NewContext();
        Assert.Empty(await context.Runs.ToListAsync());
        Assert.Empty(await context.SearchRequests.ToListAsync());
    }



    [Fact]
    public async Task CreateAsync_when_another_run_is_in_progress_and_is_not_named_is_refused_by_the_database()
    {
        await using var database = await SeededAsync();
        await AddRunAsync(database, RunStatus.InProgress, finished: null);

        await Assert.ThrowsAsync<DbUpdateException>(() => CreateAsync(database, NewRun([Expand(Mine)])));

        await using var context = database.NewContext();
        Assert.Equal(Earlier, (await context.Runs.SingleAsync()).Id);
        Assert.Empty(await context.MatrixRuns.ToListAsync());
        Assert.Empty(await context.SearchRequests.ToListAsync());
        Assert.Empty(await context.SearchItems.ToListAsync());
    }



    [Fact]
    public async Task CreateAsync_when_there_is_nothing_to_look_up_stores_the_run_alone()
    {
        await using var database = await SeededAsync();

        await CreateAsync(database, NewRun([]));

        await using var context = database.NewContext();
        Assert.Single(await context.Runs.ToListAsync());
        Assert.Empty(await context.MatrixRuns.ToListAsync());
        Assert.Empty(await context.SearchRequests.ToListAsync());
    }



    private static async Task<Guid> CreateAsync(TestDatabase database, NewRun run)
    {
        await using var context = database.NewContext();

        return await new RunStore(context).CreateAsync(run, CancellationToken.None);
    }



    private static NewRun NewRun(IReadOnlyList<SearchToExpand> searches)
    {
        return new NewRun
        {
            Trigger = "schedule",
            StartedUtc = Instant,
            Searches = searches
                .Select(search => new NewRunSearch(search.SearchId, search.Window.First, search.Window.Last, SkipReason: null))
                .ToList(),
            Expansion = Expander.Expand(searches),
        };
    }



    private static SearchToExpand Expand(Guid search, int days = 2)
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



    private static async Task AddRunAsync(TestDatabase database, RunStatus status, DateTimeOffset? finished)
    {
        await using var seed = database.NewContext();
        seed.Runs.Add(new Run { Id = Earlier, Trigger = "schedule", Status = status, StartedUtc = Instant, FinishedUtc = finished });
        await seed.SaveChangesAsync();
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Instant });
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
                FirstSeenUtc = Instant,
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
            CreatedUtc = Instant,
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
            FirstSeenUtc = Instant,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
