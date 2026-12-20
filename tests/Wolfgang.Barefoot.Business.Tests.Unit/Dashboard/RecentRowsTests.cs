using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Dashboard;

/// <summary>
/// A row of the Recent results and the searches list takes the totals the store gives for the
/// search's part of the run, and reads what the run found only when it gives none (Barefoot#828).
/// </summary>
public sealed class RecentRowsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private static readonly PartTotals Stored = new(5_000m, -20m, SearchVersion: 4);

    private readonly InMemoryResultStore _results = new();

    private readonly InMemoryDigestSource _source = new();

    private readonly RecentRows _rows;



    public RecentRowsTests()
    {
        _results.HoldSearch(Mine, Pat);
        _results.HoldRun(Mine, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));
        _source.Hold(Latest, Search());
        _source.HoldFound(Latest, Mine, [Room(4_800m)]);
        _rows = new RecentRows(new SearchRunResults(_results, _source));
    }



    [Fact]
    public async Task RowOfAsync_when_the_stored_totals_hold_gives_them_without_reading_the_run()
    {
        var row = await _rows.RowOfAsync(Facts() with { Totals = Stored }, Visibility.OnlyOf(Kim), CancellationToken.None);

        Assert.Equal((5_000m, -20m), (row.CheapestTotalAmount, row.ChangeAmount));
        Assert.Equal(LatestPart, row.SearchRunId);
    }



    [Fact]
    public async Task RowOfAsync_when_no_totals_are_stored_reads_what_the_run_found_as_the_caller_sees_it()
    {
        var mine = await _rows.RowOfAsync(Facts(), Visibility.OnlyOf(Pat), CancellationToken.None);
        var theirs = await _rows.RowOfAsync(Facts(), Visibility.OnlyOf(Kim), CancellationToken.None);

        Assert.Equal(4_800m, mine.CheapestTotalAmount);
        Assert.Null(theirs.CheapestTotalAmount);
    }



    [Fact]
    public async Task RowOfAsync_when_the_run_left_the_search_out_gives_no_totals()
    {
        var row = await _rows.RowOfAsync(Facts() with { Totals = Stored, SkipReason = "window passed" }, Visibility.OnlyOf(Pat), CancellationToken.None);

        Assert.Equal(RecentResultStatus.Skipped, row.Status);
        Assert.Null(row.SearchRunId);
        Assert.Null(row.CheapestTotalAmount);
        Assert.Null(row.ChangeAmount);
    }



    [Fact]
    public async Task RowOfAsync_when_the_run_is_in_progress_gives_the_stored_total_but_no_change()
    {
        var row = await _rows.RowOfAsync
        (
            Facts() with { Totals = Stored, Outcome = RunStatus.InProgress, DoneLookupCount = 1 },
            Visibility.OnlyOf(Pat),
            CancellationToken.None
        );

        Assert.Equal(5_000m, row.CheapestTotalAmount);
        Assert.Null(row.ChangeAmount);
        Assert.Equal(RecentResultStatus.InProgress, row.Status);
    }



    [Fact]
    public async Task ListRecentResultsAsync_when_totals_are_stored_lists_them()
    {
        var store = new InMemoryDashboardStore();
        store.Recent.Add(Facts() with { Totals = Stored });
        var service = new DashboardService(store, _results, _source, new TestCaller { PersonId = Kim });

        var row = Assert.Single(await service.ListRecentResultsAsync(CancellationToken.None));

        Assert.Equal((5_000m, -20m), (row.CheapestTotalAmount, row.ChangeAmount));
    }



    [Fact]
    public void RowOfStored_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("facts", () => RecentResults.RowOfStored(null!, Stored));
        Assert.Throws<ArgumentNullException>("totals", () => RecentResults.RowOfStored(Facts(), null!));
    }



    private static SearchRunFacts Facts()
    {
        return new SearchRunFacts
        {
            SearchId = Mine,
            SearchName = "Winter week",
            NightCount = 7,
            AdultCount = 2,
            RunId = Latest,
            SearchRunId = LatestPart,
            RunStartedUtc = Started,
            Outcome = RunStatus.Complete,
        };
    }



    private static DigestSearch Search()
    {
        return new DigestSearch
        {
            SearchId = Mine,
            Name = "Winter week",
            OwnerId = Pat,
            OwnerAddress = "pat@example.com",
            ExtraAddresses = [],
            RunStartedUtc = Started,
            FirstCheckIn = CheckIn,
            LastCheckIn = CheckIn.AddDays(28),
            NightCount = 7,
            AdultCount = 2,
            DepartureAirportCodes = [],
            Levels = [],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts = [new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: 20, WasLookedUp: true)],
        };
    }



    private static FoundRoom Room(decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Stay,
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = "Garden room",
            RoomResultId = Guid.Parse("61000000-0000-4000-8000-000000000001"),
            RoomCategoryCode = "GARDEN",
            TotalAmount = amount,
        };
    }
}
