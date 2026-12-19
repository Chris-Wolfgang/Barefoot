using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// When a search is completed for a run, the cheapest total and its change are stored with the
/// search's part of the run, worked out by the rule the Results screen reads by, with the search's
/// version the filters belong to (Barefoot#828).
/// </summary>
public sealed class SearchRunTotalsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryDigestSource _source = new();

    private readonly InMemoryDigestStore _store = new();

    private readonly SearchRunTotals _totals;



    public SearchRunTotalsTests()
    {
        _store.Hold(Latest, Mine, SearchRunStage.Aggregated);
        _source.Hold(Latest, Search() with { SearchVersion = 7 });
        _source.HoldFound
        (
            Latest,
            Mine,
            [
                Room(1, North, "Garden room", 4800m) with { Level = Club },
                Room(2, North, "Beachfront suite", 6100m) with { Level = Club },
                Room(3, South, "Ocean villa", 4500m),
            ]
        );
        _totals = new SearchRunTotals(_source, _store);
    }



    [Fact]
    public async Task StoreAsync_when_there_is_a_run_before_stores_the_cheapest_match_and_its_change()
    {
        HoldEarlierRun();

        Assert.True(await _totals.StoreAsync(Latest, Mine, CancellationToken.None));
        Assert.Equal(new PartTotals(4800m, -100m, SearchVersion: 7), _store.TotalsOf(Latest, Mine));
    }



    [Fact]
    public async Task StoreAsync_when_there_is_no_run_before_stores_the_cheapest_match_and_no_change()
    {
        Assert.True(await _totals.StoreAsync(Latest, Mine, CancellationToken.None));
        Assert.Equal(new PartTotals(4800m, ChangeAmount: null, SearchVersion: 7), _store.TotalsOf(Latest, Mine));
    }



    [Fact]
    public async Task StoreAsync_when_no_room_matches_stores_no_total()
    {
        _source.HoldFound(Latest, Mine, [Room(3, South, "Ocean villa", 4500m)]);

        Assert.True(await _totals.StoreAsync(Latest, Mine, CancellationToken.None));
        Assert.Equal(new PartTotals(CheapestTotalAmount: null, ChangeAmount: null, SearchVersion: 7), _store.TotalsOf(Latest, Mine));
    }



    [Fact]
    public async Task StoreAsync_when_read_live_gives_what_the_Results_screen_reads()
    {
        HoldEarlierRun();
        var results = new InMemoryResultStore();
        results.HoldSearch(Mine, Pat);
        results.HoldRun(Mine, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));

        await _totals.StoreAsync(Latest, Mine, CancellationToken.None);
        var live = await new SearchRunResults(results, _source).ReadSummaryAsync(LatestPart, Visibility.EveryOwner, CancellationToken.None);
        var stored = _store.TotalsOf(Latest, Mine);

        Assert.Equal(live!.CheapestTotal!.TotalAmount, stored!.CheapestTotalAmount);
        Assert.Equal(live.ChangeAmount, stored.ChangeAmount);
    }



    [Fact]
    public async Task StoreAsync_when_the_run_left_the_search_out_stores_nothing()
    {
        _source.Hold(Latest, Search() with { SkipReason = "The window has passed." });

        Assert.False(await _totals.StoreAsync(Latest, Mine, CancellationToken.None));
        Assert.Null(_store.TotalsOf(Latest, Mine));
    }



    [Fact]
    public async Task StoreAsync_when_the_search_is_not_part_of_the_run_stores_nothing()
    {
        Assert.False(await _totals.StoreAsync(Earlier, Mine, CancellationToken.None));
        Assert.Null(_store.TotalsOf(Earlier, Mine));
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("source", () => new SearchRunTotals(null!, _store));
        Assert.Throws<ArgumentNullException>("store", () => new SearchRunTotals(_source, null!));
    }



    private void HoldEarlierRun()
    {
        _source.Hold(Earlier, Search() with { RunStartedUtc = Started.AddDays(-7) });
        _source.HoldFound
        (
            Earlier,
            Mine,
            [
                Room(11, North, "Garden room", 4900m) with { Level = Club },
                Room(13, South, "Ocean villa", 4700m),
            ]
        );
        _source.HoldPreviousRun(Latest, Mine, Earlier);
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
            Levels = [Club],
            Views = [],
            Types = [],
            RequiredFeatures = [],
            Resorts =
            [
                new DigestSearchResort(North, "NTH", "North Bay", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
                new DigestSearchResort(South, "STH", "South Point", ShortName: null, DriveMinutes: 20, WasLookedUp: true),
            ],
        };
    }



    private static FoundRoom Room(byte number, Guid resortId, string name, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Stay,
            ResortId = resortId,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = name,
            RoomResultId = new Guid([number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
            RoomCategoryCode = name.ToUpperInvariant(),
            TotalAmount = amount,
        };
    }
}
