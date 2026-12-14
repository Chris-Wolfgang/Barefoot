using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// A cursor of a result list belongs to the search, run or flight set it was issued for and to the
/// filter it was issued under (Barefoot#133).
/// </summary>
public sealed class ResultServiceCursorFilterTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid Other = Guid.Parse("40000000-0000-4000-8000-000000000011");

    private static readonly Guid North = Guid.Parse("10000000-0000-4000-8000-000000000001");

    private static readonly Guid Earlier = Guid.Parse("50000000-0000-4000-8000-000000000001");

    private static readonly Guid Latest = Guid.Parse("50000000-0000-4000-8000-000000000002");

    private static readonly Guid EarlierPart = Guid.Parse("51000000-0000-4000-8000-000000000001");

    private static readonly Guid LatestPart = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly NamedValue Club = new(Guid.Parse("30000000-0000-4000-8000-000000000001"), "Club");

    private static readonly DateOnly CheckIn = new(2027, 2, 15);

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private readonly ResultService _service;



    public ResultServiceCursorFilterTests()
    {
        var store = new InMemoryResultStore();
        var source = new InMemoryDigestSource();

        store.HoldSearch(Mine, Pat);
        store.HoldSearch(Other, Pat);
        store.HoldRun(Mine, Earlier, new ResultRunResponse(EarlierPart, Started.AddDays(-7), RunStatus.Complete));
        store.HoldRun(Mine, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));
        store.HoldRun(Other, Latest, new ResultRunResponse(LatestPart, Started, RunStatus.Complete));

        source.Hold(Latest, Search());
        source.HoldFound
        (
            Latest,
            Mine,
            [
                Room(1, "Garden room", 4800m),
                Room(2, "Beachfront suite", 6100m),
                Room(3, "Garden villa", 6500m),
            ]
        );

        _service = new ResultService
        (
            store,
            source,
            new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] },
            new InMemorySettings()
        );
    }



    [Fact]
    public async Task A_cursor_of_the_runs_of_a_search_is_accepted_for_that_search()
    {
        var first = await _service.ListRunsAsync(Mine, new PageRequest(Size: 1), CancellationToken.None);

        var second = await _service.ListRunsAsync(Mine, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
    }



    [Fact]
    public async Task A_cursor_of_the_runs_of_a_search_is_refused_for_another_search()
    {
        var first = await _service.ListRunsAsync(Mine, new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListRunsAsync(Other, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task A_cursor_of_the_rows_of_a_run_is_accepted_under_the_same_filter()
    {
        var first = await _service.ListAsync(LatestPart, ResultScope.Everything, "Garden", new PageRequest(Size: 1), CancellationToken.None);

        var second = await _service.ListAsync(LatestPart, ResultScope.Everything, "Garden", new PageRequest(first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal(1, second.FirstItemIndex);
        Assert.Equal(2, second.TotalCount);
    }



    [Theory]
    [InlineData(ResultScope.MatchingFilters, "Garden")]
    [InlineData(ResultScope.Everything, "villa")]
    [InlineData(ResultScope.Everything, null)]
    public async Task A_cursor_of_the_rows_of_a_run_is_refused_under_another_filter(ResultScope scope, string? find)
    {
        var first = await _service.ListAsync(LatestPart, ResultScope.Everything, "Garden", new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListAsync(LatestPart, scope, find, new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task A_cursor_of_the_rows_of_a_run_is_refused_for_another_run()
    {
        var first = await _service.ListAsync(LatestPart, ResultScope.Everything, "Garden", new PageRequest(Size: 1), CancellationToken.None);

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListAsync(EarlierPart, ResultScope.Everything, "Garden", new PageRequest(first.NextCursor, Size: 1), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task A_cursor_of_the_options_of_a_flight_set_is_refused_for_another_flight_set()
    {
        var flightSet = Guid.Parse("70000000-0000-4000-8000-000000000001");

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListFlightOptionsAsync(Guid.Parse("70000000-0000-4000-8000-000000000002"), FareCursor(flightSet), CancellationToken.None)
        );

        Assert.Same(PageErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task A_cursor_of_the_options_of_a_flight_set_passes_the_page_check_for_that_flight_set()
    {
        var flightSet = Guid.Parse("70000000-0000-4000-8000-000000000001");

        // The page is accepted, so the set itself is looked for, and there is none.
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.ListFlightOptionsAsync(flightSet, FareCursor(flightSet), CancellationToken.None)
        );

        Assert.Same(ResultErrors.FlightSetNotFound, refused.Code);
    }



    private static PageRequest FareCursor(Guid flightSetId)
    {
        var cursor = new PageCursor
        {
            Sort = "fareAmount",
            IsBefore = false,
            SortValue = KeysetSlice.Amount(500m),
            RowId = Guid.Empty,
            FirstItemIndex = 1,
            TotalCount = 2,
            Filter = PageFilter.Of(flightSetId.ToString()),
        };

        return new PageRequest(After: cursor.Encode(), Size: 1);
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
            ],
        };
    }



    private static FoundRoom Room(byte number, string name, decimal amount)
    {
        return new FoundRoom
        {
            SearchItemId = Guid.Parse("20000000-0000-4000-8000-000000000001"),
            ResortId = North,
            CheckIn = CheckIn,
            CheckOut = CheckIn.AddDays(7),
            RoomCategoryId = Guid.Parse("60000000-0000-4000-8000-000000000001"),
            RoomName = name,
            RoomResultId = new Guid([number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]),
            RoomCategoryCode = name.ToUpperInvariant(),
            TotalAmount = amount,
            Level = Club,
        };
    }
}
