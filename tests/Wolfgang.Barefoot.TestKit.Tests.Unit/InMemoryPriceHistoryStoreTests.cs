using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory price history store answers a search to whoever sees its owner, answers rooms and
/// prices as a test gave them, and records the last read of each.
/// </summary>
public sealed class InMemoryPriceHistoryStoreTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid SearchId = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private static readonly Guid ResortId = Guid.Parse("40000000-0000-4000-8000-000000000004");

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 6, 0, 0, TimeSpan.Zero);

    private readonly InMemoryPriceHistoryStore _store = new();



    [Fact]
    public async Task ReadSearchAsync_when_the_owner_is_seen_answers_the_search()
    {
        var search = Search();
        _store.Searches[SearchId] = search;

        Assert.Same(search, await _store.ReadSearchAsync(SearchId, Visibility.OnlyOf(Pat), CancellationToken.None));
    }



    [Fact]
    public async Task ReadSearchAsync_when_the_owner_is_not_seen_answers_nothing()
    {
        _store.Searches[SearchId] = Search();

        Assert.Null(await _store.ReadSearchAsync(SearchId, Visibility.OnlyOf(Kim), CancellationToken.None));
    }



    [Fact]
    public async Task ReadSearchAsync_when_there_is_no_such_search_answers_nothing()
    {
        Assert.Null(await _store.ReadSearchAsync(SearchId, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadSearchAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => _store.ReadSearchAsync(SearchId, Visibility.EveryOwner, new CancellationToken(canceled: true))
        );
    }



    [Fact]
    public async Task ReadRoomsAsync_when_rooms_were_given_answers_them_and_records_the_read()
    {
        var room = new StoredRoom(Guid.NewGuid(), "Ocean suite", new DateOnly(2027, 2, 6));
        _store.Rooms.Add(room);

        Assert.Equal([room], await _store.ReadRoomsAsync(SearchId, ResortId, CancellationToken.None));
        Assert.Equal((SearchId, ResortId), _store.LastRoomsRead);
    }



    [Fact]
    public async Task ReadRoomsAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => _store.ReadRoomsAsync(SearchId, ResortId, new CancellationToken(canceled: true))
        );
        Assert.Null(_store.LastRoomsRead);
    }



    [Fact]
    public async Task ReadPricesAsync_when_prices_were_given_answers_them_and_records_the_lookup()
    {
        var price = new StoredPrice(Now, 4800m, 700m);
        _store.Prices.Add(price);
        var lookup = new PriceLookup(ResortId, Guid.NewGuid(), new DateOnly(2027, 2, 6), new DateOnly(2027, 2, 13), 2, 0, 0);

        Assert.Equal([price], await _store.ReadPricesAsync(lookup, CancellationToken.None));
        Assert.Same(lookup, _store.LastLookup);
    }



    [Fact]
    public async Task ReadPricesAsync_when_given_no_lookup_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _store.ReadPricesAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task ReadPricesAsync_when_cancelled_throws()
    {
        var lookup = new PriceLookup(ResortId, Guid.NewGuid(), new DateOnly(2027, 2, 6), new DateOnly(2027, 2, 13), 2, 0, 0);

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => _store.ReadPricesAsync(lookup, new CancellationToken(canceled: true))
        );
        Assert.Null(_store.LastLookup);
    }



    private static PriceHistorySearch Search()
    {
        return new PriceHistorySearch(Pat, 7, 2, 0, 0, Cabin: null, [ResortId]);
    }
}
