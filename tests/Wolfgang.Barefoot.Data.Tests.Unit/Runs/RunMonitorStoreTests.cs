using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run monitor store reads the run in flight with its work counted (Barefoot#117; DESIGN §12).
/// On SQLite.
/// </summary>
public sealed class RunMonitorStoreTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid First = Id(10);

    private static readonly Guid Second = Id(11);

    private static readonly Guid Skipped = Id(12);

    private static readonly Guid Bay = Id(20);

    private static readonly Guid Gateway = Id(30);

    private static readonly Guid Home = Id(31);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);

    private static readonly DateOnly CheckIn = new(2027, 1, 9);

    [Fact]
    public void Constructor_when_the_context_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("context", () => new RunMonitorStore(null!));
    }



    [Fact]
    public async Task ReadCurrentAsync_when_no_run_is_in_progress_gives_null()
    {
        await using var database = await SeededAsync();
        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(NewRun(Id(90), Now, RunStatus.Complete));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        Assert.Null(await new RunMonitorStore(context).ReadCurrentAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadCurrentAsync_when_a_run_is_in_progress_counts_its_work_and_lists_the_searches_it_covers()
    {
        await using var database = await SeededAsync();
        var runId = Id(90);
        await using (var seed = database.NewContext())
        {
            var run = NewRun(runId, Now, RunStatus.InProgress);
            run.WorkerName = "worker-1";
            run.LastClaimUtc = Now.AddMinutes(5);
            seed.Runs.Add(run);
            seed.MatrixRuns.Add(Part(Id(50), runId, First, SearchRunStage.Downloaded));
            seed.MatrixRuns.Add(Part(Id(51), runId, Second, SearchRunStage.Exploded));
            seed.MatrixRuns.Add(Part(Id(52), runId, Skipped, SearchRunStage.Exploded, "The window has passed."));
            seed.SearchRequests.Add(Request(Id(60), runId, 0, WorkStatus.Succeeded));
            seed.SearchRequests.Add(Request(Id(61), runId, 1, WorkStatus.Failed));
            seed.SearchRequests.Add(Request(Id(62), runId, 2, WorkStatus.Pending));
            seed.SearchItems.Add(Item(Id(70), Id(50), Id(60)));
            seed.SearchItems.Add(Item(Id(71), Id(50), Id(61)));
            seed.SearchItems.Add(Item(Id(72), Id(51), Id(61)));
            seed.SearchItems.Add(Item(Id(73), Id(51), Id(62)));
            seed.FlightSets.Add(Flights(Id(80), runId, 0, WorkStatus.NotAvailable));
            seed.FlightSets.Add(Flights(Id(81), runId, 1, WorkStatus.Pending));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var current = await new RunMonitorStore(context).ReadCurrentAsync(CancellationToken.None);

        Assert.NotNull(current);
        Assert.Equal(runId, current.Id);
        Assert.Equal("schedule", current.Trigger);
        Assert.Equal(Now, current.StartedUtc);
        Assert.Equal("worker-1", current.WorkerName);
        Assert.Equal(Now.AddMinutes(5), current.LastClaimUtc);
        Assert.Equal(new WorkProgress(DoneCount: 2, TotalCount: 3, FailedCount: 1), current.Lookups);
        Assert.Equal(new WorkProgress(DoneCount: 1, TotalCount: 2, FailedCount: 0), current.FlightSets);
        Assert.Equal
        (
            [
                new SearchProgressResponse(Second, "Second", "Pat Example", SearchRunStage.Exploded, new WorkProgress(1, 2, 1), 70),
                new SearchProgressResponse(First, "First", "Pat Example", SearchRunStage.Downloaded, new WorkProgress(2, 2, 1), 50),
            ],
            current.Searches
        );
    }



    [Fact]
    public async Task ReadCurrentAsync_when_searches_share_a_run_order_lists_them_in_the_order_they_were_created_then_by_id()
    {
        await using var database = await SeededAsync();
        var runId = Id(90);
        var earlier = Id(13);
        var later = Id(14);
        await using (var seed = database.NewContext())
        {
            seed.SearchMatrices.Add(Search(earlier, "Earlier", runOrder: 50, Now.AddMinutes(-1)));
            seed.SearchMatrices.Add(Search(later, "Later", runOrder: 50, Now));
            seed.Runs.Add(NewRun(runId, Now, RunStatus.InProgress));
            seed.MatrixRuns.Add(Part(Id(50), runId, later, SearchRunStage.Exploded));
            seed.MatrixRuns.Add(Part(Id(51), runId, First, SearchRunStage.Exploded));
            seed.MatrixRuns.Add(Part(Id(52), runId, earlier, SearchRunStage.Exploded));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var current = await new RunMonitorStore(context).ReadCurrentAsync(CancellationToken.None);

        Assert.NotNull(current);
        Assert.Equal([earlier, First, later], current.Searches.Select(search => search.SearchId));
    }



    private static Run NewRun(Guid id, DateTimeOffset startedUtc, RunStatus status)
    {
        return new Run
        {
            Id = id,
            Trigger = "schedule",
            Status = status,
            StartedUtc = startedUtc,
        };
    }



    private static MatrixRun Part(Guid id, Guid runId, Guid searchId, SearchRunStage stage, string? skipReason = null)
    {
        return new MatrixRun
        {
            Id = id,
            RunId = runId,
            SearchMatrixId = searchId,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn,
            Stage = stage,
            SkipReason = skipReason,
        };
    }



    private static SearchRequest Request(Guid id, Guid runId, int day, WorkStatus status)
    {
        return new SearchRequest
        {
            Id = id,
            RunId = runId,
            ResortId = Bay,
            CheckIn = CheckIn.AddDays(day),
            CheckOut = CheckIn.AddDays(day + 7),
            AdultCount = 2,
            RunOrder = 50,
            Status = status,
        };
    }



    private static SearchItem Item(Guid id, Guid partId, Guid requestId)
    {
        return new SearchItem
        {
            Id = id,
            MatrixRunId = partId,
            SearchRequestId = requestId,
        };
    }



    private static FlightSet Flights(Guid id, Guid runId, int day, WorkStatus status)
    {
        return new FlightSet
        {
            Id = id,
            RunId = runId,
            OriginAirportId = Home,
            GatewayAirportId = Gateway,
            DepartDate = CheckIn.AddDays(day),
            ReturnDate = CheckIn.AddDays(day + 7),
            Cabin = Cabin.Economy,
            AdultCount = 2,
            Status = status,
        };
    }



    private static async Task<TestDatabase> SeededAsync()
    {
        var database = await TestDatabase.CreateAsync();

        await using var seed = database.NewContext();
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add(Search(First, "First", runOrder: 50, Now));
        seed.SearchMatrices.Add(Search(Second, "Second", runOrder: 70, Now.AddMinutes(1)));
        seed.SearchMatrices.Add(Search(Skipped, "Skipped", runOrder: 90, Now));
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



    private static SearchMatrix Search(Guid id, string name, int runOrder, DateTimeOffset createdUtc)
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
            RunOrder = runOrder,
            CreatedUtc = createdUtc,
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
