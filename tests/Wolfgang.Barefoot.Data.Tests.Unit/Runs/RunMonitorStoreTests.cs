using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// The run monitor store reads the run in flight with its work counted, and the runs that are over
/// a page at a time (Barefoot#117, Barefoot#118; DESIGN §12). On SQLite.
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

    private static readonly PageSort Latest = RunLists.Latest;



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



    [Fact]
    public async Task ListHistoryAsync_when_the_query_is_null_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);

        await Assert.ThrowsAsync<ArgumentNullException>("query", () => store.ListHistoryAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ListHistoryAsync_when_runs_are_over_gives_them_latest_first_with_their_work_and_digests_counted()
    {
        await using var database = await SeededAsync();
        var older = Id(90);
        var newer = Id(91);
        await using (var seed = database.NewContext())
        {
            var finished = NewRun(older, Now, RunStatus.Incomplete);
            finished.ResumedUtc = Now.AddHours(1);
            finished.FinishedUtc = Now.AddHours(2);
            finished.WorkedSecondsBeforeResume = 600;
            finished.AbortReason = "The breaker tripped.";
            seed.Runs.Add(finished);
            seed.Runs.Add(NewRun(newer, Now.AddDays(1), RunStatus.Complete));
            seed.Runs.Add(NewRun(Id(92), Now.AddDays(2), RunStatus.InProgress));
            seed.MatrixRuns.Add(Part(Id(50), older, First, SearchRunStage.Emailed));
            seed.MatrixRuns.Add(Part(Id(51), newer, First, SearchRunStage.Emailed));
            seed.SearchRequests.Add(Request(Id(60), older, 0, WorkStatus.Succeeded));
            seed.SearchRequests.Add(Request(Id(61), older, 1, WorkStatus.Failed));
            seed.SearchRequests.Add(Request(Id(62), older, 2, WorkStatus.Pending));
            seed.SearchRequests.Add(Request(Id(63), newer, 0, WorkStatus.Succeeded));
            seed.FlightSets.Add(Flights(Id(80), older, 0, WorkStatus.Failed));
            seed.DigestDeliveries.Add(Delivery(Id(100), Id(50), DeliveryStatus.Sent));
            seed.DigestDeliveries.Add(Delivery(Id(101), Id(50), DeliveryStatus.Sent));
            seed.DigestDeliveries.Add(Delivery(Id(102), Id(50), DeliveryStatus.Failed));
            seed.DigestDeliveries.Add(Delivery(Id(103), Id(50), DeliveryStatus.Pending));
            seed.DigestDeliveries.Add(Delivery(Id(104), Id(51), DeliveryStatus.Failed));
            seed.DigestDeliveries.Add(Delivery(Id(105), Id(51), DeliveryStatus.Failed));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();

        var page = await new RunMonitorStore(context).ListHistoryAsync(Query(), CancellationToken.None);

        Assert.Equal(2, page.TotalCount);
        Assert.Null(page.NextCursor);
        Assert.Equal
        (
            [
                new PastRun
                (
                    newer, "schedule", RunStatus.Complete, Now.AddDays(1), null, null, 0, null,
                    new WorkProgress(1, 1, 0), new WorkProgress(0, 0, 0), 0, 2
                ),
                new PastRun
                (
                    older, "schedule", RunStatus.Incomplete, Now, Now.AddHours(1), Now.AddHours(2), 600, "The breaker tripped.",
                    new WorkProgress(2, 3, 1), new WorkProgress(1, 1, 1), 2, 1
                ),
            ],
            page.Items
        );
    }



    [Fact]
    public async Task ListHistoryAsync_when_runs_share_a_start_pages_through_them_by_id_both_ways()
    {
        await using var database = await SeededAsync();
        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(NewRun(Id(90), Now, RunStatus.Complete));
            seed.Runs.Add(NewRun(Id(91), Now, RunStatus.Complete));
            seed.Runs.Add(NewRun(Id(92), Now.AddDays(1), RunStatus.Failed));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);

        var first = await store.ListHistoryAsync(Query(size: 2), CancellationToken.None);
        Assert.True(PageCursor.TryDecode(first.NextCursor, out var next));
        var second = await store.ListHistoryAsync(new PageQuery(Latest, 2, next), CancellationToken.None);
        Assert.True(PageCursor.TryDecode(second.PreviousCursor, out var previous));
        var back = await store.ListHistoryAsync(new PageQuery(Latest, 2, previous), CancellationToken.None);

        Assert.Equal([Id(92), Id(91)], first.Items.Select(run => run.Id));
        Assert.Equal([Id(90)], second.Items.Select(run => run.Id));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.Equal(3, second.TotalCount);
        Assert.Equal([Id(92), Id(91)], back.Items.Select(run => run.Id));
    }



    [Fact]
    public async Task ListHistoryAsync_when_the_order_is_oldest_first_gives_the_earliest_run_first()
    {
        await using var database = await SeededAsync();
        await using (var seed = database.NewContext())
        {
            seed.Runs.Add(NewRun(Id(90), Now.AddDays(1), RunStatus.Complete));
            seed.Runs.Add(NewRun(Id(91), Now, RunStatus.Complete));
            await seed.SaveChangesAsync();
        }

        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);
        var oldest = new PageSort(RunLists.Started, IsDescending: false);

        var first = await store.ListHistoryAsync(new PageQuery(oldest, 1, Cursor: null), CancellationToken.None);
        Assert.True(PageCursor.TryDecode(first.NextCursor, out var next));
        var second = await store.ListHistoryAsync(new PageQuery(oldest, 1, next), CancellationToken.None);

        Assert.Equal([Id(91)], first.Items.Select(run => run.Id));
        Assert.Equal([Id(90)], second.Items.Select(run => run.Id));
    }



    [Fact]
    public async Task ListHistoryAsync_when_the_cursor_holds_no_instant_throws()
    {
        await using var database = await SeededAsync();
        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);
        var cursor = new PageCursor
        {
            Sort = Latest.Text,
            IsBefore = false,
            SortValue = "not an instant",
            RowId = Id(90),
            FirstItemIndex = 25,
            TotalCount = 30,
        };

        await Assert.ThrowsAsync<FormatException>
        (
            () => store.ListHistoryAsync(new PageQuery(Latest, 25, cursor), CancellationToken.None)
        );
    }



    private static PageQuery Query(int size = 25)
    {
        return new PageQuery(Latest, size, Cursor: null);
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



    private static DigestDelivery Delivery(Guid id, Guid partId, DeliveryStatus status)
    {
        return new DigestDelivery
        {
            Id = id,
            MatrixRunId = partId,
            RecipientAddress = "pat@example.com",
            Subject = "Your trips",
            HtmlBody = "<p>Trips</p>",
            TextBody = "Trips",
            Status = status,
            CreatedUtc = Now,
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
