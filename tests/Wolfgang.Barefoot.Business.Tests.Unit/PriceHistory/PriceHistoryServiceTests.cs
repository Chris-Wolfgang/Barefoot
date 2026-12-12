using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Contracts.PriceHistory;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.PriceHistory;

/// <summary>
/// The price history service reads one room of a search's stay across runs, from the caller's own
/// searches or, for an Admin, from every owner's (DESIGN §12, Price history; Barefoot#100, #101, #102).
/// </summary>
public sealed class PriceHistoryServiceTests
{
    private static readonly Guid Pat = Guid.Parse("78000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("78000000-0000-4000-8000-000000000002");

    private static readonly Guid SearchId = Guid.Parse("78000000-0000-4000-8000-000000000003");

    private static readonly Guid Bay = Guid.Parse("78000000-0000-4000-8000-000000000004");

    private static readonly Guid Cove = Guid.Parse("78000000-0000-4000-8000-000000000005");

    private static readonly Guid Ocean = Guid.Parse("78000000-0000-4000-8000-000000000006");

    private static readonly Guid Garden = Guid.Parse("78000000-0000-4000-8000-000000000007");

    private static readonly Guid Phl = Guid.Parse("78000000-0000-4000-8000-000000000008");

    private static readonly DateOnly CheckIn = new(2027, 2, 6);

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryPriceHistoryStore _store = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Editor] };

    private readonly PriceHistoryService _service;



    public PriceHistoryServiceTests()
    {
        _store.Searches[SearchId] = new PriceHistorySearch(Pat, NightCount: 7, AdultCount: 2, ChildCount: 1, InfantCount: 0, Cabin.Business, [Bay]);
        _service = new PriceHistoryService(_store, _caller);
    }



    [Fact]
    public async Task GetAsync_when_the_caller_asks_for_their_own_captures_reads_the_searchs_stay_from_their_searches()
    {
        await _service.GetAsync
        (
            new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Phl, From: new DateOnly(2026, 11, 1)),
            CancellationToken.None
        );

        Assert.Equal
        (
            new PriceLookup(Bay, Ocean, CheckIn, CheckIn.AddDays(7), AdultCount: 2, ChildCount: 1, InfantCount: 0)
            {
                DepartureAirportId = Phl,
                Cabin = Cabin.Business,
                OwnerId = Pat,
                FromUtc = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero),
            },
            _store.LastLookup
        );
    }



    [Fact]
    public async Task GetAsync_when_an_airport_is_given_answers_each_capture_with_its_total_and_its_change()
    {
        _store.Prices.Add(new StoredPrice(Now.AddDays(-20), 4800m, 700m));
        _store.Prices.Add(new StoredPrice(Now.AddDays(-10), RoomAmount: null, CheapestFareAmount: null));
        _store.Prices.Add(new StoredPrice(Now.AddDays(-5), 4600m, 650m));

        var history = await _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Phl), CancellationToken.None);

        Assert.Equal((7, 2, 1, 0), (history.NightCount, history.AdultCount, history.ChildCount, history.InfantCount));
        Assert.Equal
        (
            [
                new PriceCaptureResponse(Now.AddDays(-20), 4800m, 700m, 5500m, ChangeAmount: null),
                new PriceCaptureResponse(Now.AddDays(-10), RoomAmount: null, CheapestFareAmount: null, TotalAmount: null, ChangeAmount: null),
                new PriceCaptureResponse(Now.AddDays(-5), 4600m, 650m, 5250m, -250m),
            ],
            history.Captures
        );
    }



    [Fact]
    public async Task GetAsync_when_no_airport_is_given_reads_every_capture_and_changes_the_room_price()
    {
        _store.Prices.Add(new StoredPrice(Now.AddDays(-20), 4800m, CheapestFareAmount: null));
        _store.Prices.Add(new StoredPrice(Now.AddDays(-5), 4600m, CheapestFareAmount: null));

        var history = await _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn), CancellationToken.None);

        Assert.Equal([null, -200m], history.Captures.Select(capture => capture.ChangeAmount));
        Assert.Null(_store.LastLookup!.DepartureAirportId);
        Assert.Null(_store.LastLookup.FromUtc);
    }



    [Fact]
    public async Task GetAsync_when_an_Admin_asks_for_every_users_captures_reads_every_owners()
    {
        _caller.Roles = [AppRoles.Admin];

        await _service.GetAsync
        (
            new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Scope: PriceHistoryScope.AllUsers),
            CancellationToken.None
        );

        Assert.Null(_store.LastLookup!.OwnerId);
    }



    [Fact]
    public async Task GetAsync_when_an_Editor_asks_for_every_users_captures_is_forbidden()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Scope: PriceHistoryScope.AllUsers), CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Forbidden, refused.Code);
        Assert.Null(_store.LastLookup);
    }



    [Fact]
    public async Task GetAsync_when_the_scope_is_not_known_is_malformed()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn, Scope: (PriceHistoryScope)7), CancellationToken.None)
        );

        Assert.Same(GeneralErrors.Malformed, refused.Code);
    }



    [Fact]
    public async Task GetAsync_when_nobody_is_signed_in_is_refused()
    {
        _caller.PersonId = null;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn), CancellationToken.None)
        );

        Assert.Same(GeneralErrors.NotSignedIn, refused.Code);
    }



    [Fact]
    public async Task GetAsync_when_the_search_is_someone_elses_answers_not_found()
    {
        _caller.PersonId = Kim;

        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetAsync(new PriceHistoryQuery(SearchId, Bay, Ocean, CheckIn), CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
        Assert.Null(_store.LastLookup);
    }



    [Fact]
    public async Task GetAsync_when_the_resort_is_not_the_searchs_answers_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetAsync(new PriceHistoryQuery(SearchId, Cove, Ocean, CheckIn), CancellationToken.None)
        );

        Assert.Same(PriceHistoryErrors.ResortNotSearched, refused.Code);
        Assert.Equal($"Search {SearchId} does not look at resort {Cove}.", refused.Message);
        Assert.Null(_store.LastLookup);
    }



    [Fact]
    public async Task GetAsync_when_given_no_query_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _service.GetAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task GetOptionsAsync_when_the_search_found_rooms_offers_each_room_and_check_in_once()
    {
        _store.Rooms.Add(new StoredRoom(Ocean, "Ocean suite", CheckIn.AddDays(1)));
        _store.Rooms.Add(new StoredRoom(Garden, "Garden room", CheckIn));
        _store.Rooms.Add(new StoredRoom(Ocean, "Ocean suite", CheckIn));

        var options = await _service.GetOptionsAsync(SearchId, Bay, CancellationToken.None);

        Assert.Equal([new PriceHistoryRoomOption(Garden, "Garden room"), new PriceHistoryRoomOption(Ocean, "Ocean suite")], options.Rooms);
        Assert.Equal([CheckIn, CheckIn.AddDays(1)], options.CheckIns);
        Assert.Equal((SearchId, Bay), _store.LastRoomsRead);
    }



    [Fact]
    public async Task GetOptionsAsync_when_the_search_is_not_seen_answers_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetOptionsAsync(Guid.NewGuid(), Bay, CancellationToken.None)
        );

        Assert.Same(SearchStateErrors.NotFound, refused.Code);
        Assert.Null(_store.LastRoomsRead);
    }



    [Fact]
    public async Task GetOptionsAsync_when_the_resort_is_not_the_searchs_answers_not_found()
    {
        var refused = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.GetOptionsAsync(SearchId, Cove, CancellationToken.None)
        );

        Assert.Same(PriceHistoryErrors.ResortNotSearched, refused.Code);
        Assert.Null(_store.LastRoomsRead);
    }



    [Fact]
    public void Constructor_when_given_no_store_or_caller_throws()
    {
        Assert.Throws<ArgumentNullException>("store", () => new PriceHistoryService(null!, _caller));
        Assert.Throws<ArgumentNullException>("caller", () => new PriceHistoryService(_store, null!));
    }
}
