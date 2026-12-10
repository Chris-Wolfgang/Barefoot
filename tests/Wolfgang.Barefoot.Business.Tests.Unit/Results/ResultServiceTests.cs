using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// The result service reads what a run found for a search the caller sees, as rows compared with
/// the run a digest compares with (DESIGN §12, Results).
/// </summary>
public sealed class ResultServiceTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid South = Guid.Parse("10000000-0000-4000-8000-000000000002");

    private static readonly Guid Offline = Guid.Parse("10000000-0000-4000-8000-000000000003");

    private static readonly Guid Stay = Guid.Parse("20000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid EarlierPart = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryResultStore _store = new();

    private readonly InMemoryDigestSource _source = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly ResultService _service;



    public ResultServiceTests()
    {
        _store.HoldSearch(Mine, Pat);
        _store.HoldRun(Mine, Earlier, new ResultRunResponse(EarlierPart, Started.AddDays(-7), RunStatus.Complete));
        _store.HoldRun(Mine, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Incomplete));

        _source.Hold(Latest, Search());
        _source.HoldFound
        (
            Latest,
            Mine,
            [
                Room(1, North, "Garden room", 4800m) with { Level = Club },
                Room(2, North, "Beachfront suite", 6100m) with { Level = Club },
                Room(3, South, "Ocean villa", 4500m),
                Room(4, South, "Garden room", 5000m) with { Level = Club, CheckIn = CheckIn.AddDays(7) },
            ]
        );
        _source.Hold(Earlier, Search() with { RunStartedUtc = Started.AddDays(-7) });
        _source.HoldFound
        (
            Earlier,
            Mine,
            [
                Room(11, North, "Garden room", 4900m) with { Level = Club },
                Room(12, North, "Beachfront suite", 6300m) with { Level = Club },
            ]
        );
        _source.HoldPreviousRun(Latest, Mine, Earlier);

        _service = new ResultService(_store, _source, _caller);
    }



    [Fact]
    public async Task ListRunsAsync_when_the_search_is_seen_lists_its_runs_latest_first()
    {
        var page = await _service.ListRunsAsync(Mine, new PageRequest(), CancellationToken.None);

        Assert.Equal([LatestPart, EarlierPart], page.Items.Select(run => run.SearchRunId));
        Assert.Equal(2, page.TotalCount);
    }



    [Fact]
    public async Task ListRunsAsync_when_the_caller_does_not_see_the_search_refuses_as_not_found()
    {
        _caller.PersonId = Kim;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListRunsAsync(Mine, new PageRequest(), CancellationToken.None));

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task ListRunsAsync_when_an_Admin_reads_another_owners_search_lists_its_runs()
    {
        _caller.PersonId = Kim;
        _caller.Roles = [AppRoles.Admin];

        var page = await _service.ListRunsAsync(Mine, new PageRequest(Sort: "capturedUtc"), CancellationToken.None);

        Assert.Equal([EarlierPart, LatestPart], page.Items.Select(run => run.SearchRunId));
    }



    [Fact]
    public async Task ListRunsAsync_when_the_page_is_malformed_refuses_it()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListRunsAsync(Mine, new PageRequest(Sort: "totalAmount"), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task GetSummaryAsync_when_the_run_has_a_previous_run_counts_and_compares_with_it()
    {
        var summary = await _service.GetSummaryAsync(LatestPart, CancellationToken.None);

        Assert.Equal(3, summary.MatchCount);
        Assert.Equal(4, summary.FoundCount);
        Assert.Equal(4800m, summary.CheapestRoomAmount);
        Assert.Equal(new CheapestTotalResponse(4800m, "North Bay", CheckIn, AirportCode: null), summary.CheapestTotal);
        Assert.Equal(-100m, summary.ChangeAmount);
        Assert.Equal(Started.AddDays(-7), summary.PreviousCapturedUtc);
        Assert.Equal(["Closed Key"], summary.OfflineResorts);
    }



    [Fact]
    public async Task GetSummaryAsync_when_the_run_has_no_previous_run_compares_with_nothing()
    {
        var summary = await _service.GetSummaryAsync(EarlierPart, CancellationToken.None);

        Assert.Equal(2, summary.FoundCount);
        Assert.Null(summary.ChangeAmount);
        Assert.Null(summary.PreviousCapturedUtc);
    }



    [Fact]
    public async Task GetSummaryAsync_when_the_previous_run_is_not_readable_compares_with_nothing()
    {
        _source.HoldPreviousRun(Latest, Mine, Guid.Parse("50000000-0000-4000-8000-000000000099"));

        var summary = await _service.GetSummaryAsync(LatestPart, CancellationToken.None);

        Assert.Null(summary.PreviousCapturedUtc);
    }



    [Fact]
    public async Task GetSummaryAsync_when_the_part_is_unknown_or_not_seen_refuses_as_not_found()
    {
        var unknown = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetSummaryAsync(Guid.Empty, CancellationToken.None));
        _caller.PersonId = Kim;
        var unseen = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetSummaryAsync(LatestPart, CancellationToken.None));

        Assert.Same(RunErrors.NotFound, unknown.Code);
        Assert.Same(RunErrors.NotFound, unseen.Code);
    }



    [Fact]
    public async Task GetSummaryAsync_when_the_search_is_not_readable_for_the_run_refuses_as_not_found()
    {
        var orphan = Guid.Parse("51000000-0000-4000-8000-000000000003");
        _store.HoldRun(Mine, Guid.Parse("50000000-0000-4000-8000-000000000003"), new ResultRunResponse(orphan, Started, RunStatus.Failed));

        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.GetSummaryAsync(orphan, CancellationToken.None));

        Assert.Same(RunErrors.NotFound, refused.Code);
    }



    [Fact]
    public async Task ListAsync_when_no_scope_or_order_is_named_lists_the_matches_cheapest_total_first()
    {
        var page = await _service.ListAsync(LatestPart, ResultScope.MatchingFilters, find: null, new PageRequest(), CancellationToken.None);

        Assert.Equal([4800m, 5000m, 6100m], page.Items.Select(row => row.TotalAmount));
        Assert.Equal((-100m, false), (page.Items[0].ChangeAmount, page.Items[0].IsNew));
        Assert.True(page.Items[1].IsNew);
    }



    [Fact]
    public async Task ListAsync_when_everything_is_asked_for_lists_the_rows_outside_the_filters_too()
    {
        var page = await _service.ListAsync(LatestPart, ResultScope.Everything, find: "  ", new PageRequest(), CancellationToken.None);

        Assert.Equal([4500m, 4800m, 5000m, 6100m], page.Items.Select(row => row.TotalAmount));
        Assert.False(page.Items[0].MatchesFilters);
    }



    [Fact]
    public async Task ListAsync_when_text_is_given_lists_the_rows_whose_resort_or_room_contains_it()
    {
        var byRoom = await _service.ListAsync(LatestPart, ResultScope.Everything, " garden ", new PageRequest(), CancellationToken.None);
        var byResort = await _service.ListAsync(LatestPart, ResultScope.Everything, "south", new PageRequest(), CancellationToken.None);

        Assert.Equal([1, 4], byRoom.Items.Select(row => (int)row.Id.ToByteArray()[0]));
        Assert.Equal([3, 4], byResort.Items.Select(row => (int)row.Id.ToByteArray()[0]));
    }



    [Theory]
    [InlineData("roomAmount", new[] { 3, 1, 4, 2 })]
    [InlineData("-roomAmount", new[] { 2, 4, 1, 3 })]
    [InlineData("checkIn", new[] { 1, 2, 3, 4 })]
    [InlineData("-resortName", new[] { 4, 3, 2, 1 })]
    public async Task ListAsync_when_an_order_is_named_lists_the_rows_in_it(string sort, int[] expected)
    {
        var page = await _service.ListAsync(LatestPart, ResultScope.Everything, find: null, new PageRequest(Sort: sort), CancellationToken.None);

        Assert.Equal(expected, page.Items.Select(row => (int)row.Id.ToByteArray()[0]));
    }



    [Fact]
    public async Task ListAsync_when_the_page_is_malformed_refuses_it_before_reading()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>(() => _service.ListAsync(Guid.Empty, ResultScope.Everything, find: null, new PageRequest(Size: 0), CancellationToken.None));

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task ListFlightOptionsAsync_when_called_is_not_supported_yet()
    {
        var refused = await Assert.ThrowsAsync<NotSupportedException>(() => _service.ListFlightOptionsAsync(Guid.Empty, new PageRequest(), CancellationToken.None));

        Assert.Contains("Barefoot#97", refused.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Constructor_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new ResultService(null!, _source, _caller));
        Assert.Throws<ArgumentNullException>("source", () => new ResultService(_store, null!, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new ResultService(_store, _source, null!));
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
                new DigestSearchResort(Offline, "CKY", "Closed Key Resort", ShortName: "Closed Key", DriveMinutes: null, WasLookedUp: false),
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
