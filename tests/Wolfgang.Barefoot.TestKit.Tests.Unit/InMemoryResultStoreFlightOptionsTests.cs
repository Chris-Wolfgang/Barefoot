using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryResultStoreFlightOptionsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");

    private static readonly Guid Shared = Guid.Parse("5a607182-93a4-4b5c-8d6e-7f8091a2b3c4");

    private static readonly StoredFlightOption Option = new
    (
        Guid.Parse("9d0a1b2c-3d4e-4f50-8a1b-2c3d4e5f6071"),
        1224.50m,
        Direction(),
        Direction()
    );

    private readonly InMemoryResultStore _store = new();



    public InMemoryResultStoreFlightOptionsTests()
    {
        _store.HoldSearch(Mine, Pat);
        _store.HoldSearch(Theirs, Kim);
        _store.HoldFlightSet(Shared, Theirs, [Option]);
        _store.HoldFlightSet(Shared, Mine, [Option]);
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_a_search_that_wanted_the_set_is_seen_gives_its_round_trips()
    {
        Assert.Equal([Option], await _store.ReadFlightOptionsAsync(Shared, Visibility.OnlyOf(Pat), CancellationToken.None));
        Assert.Equal([Option], await _store.ReadFlightOptionsAsync(Shared, Visibility.OnlyOf(Kim), CancellationToken.None));
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_no_search_that_wanted_the_set_is_seen_or_it_is_not_held_gives_nothing()
    {
        Assert.Null(await _store.ReadFlightOptionsAsync(Shared, Visibility.OnlyOf(Guid.Empty), CancellationToken.None));
        Assert.Null(await _store.ReadFlightOptionsAsync(Guid.Empty, Visibility.EveryOwner, CancellationToken.None));
    }



    [Fact]
    public async Task ReadFlightOptionsAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadFlightOptionsAsync(Shared, Visibility.EveryOwner, new CancellationToken(canceled: true)));
    }



    [Fact]
    public void HoldFlightSet_when_given_no_options_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => _store.HoldFlightSet(Shared, Mine, null!));
    }



    private static StoredFlightDirection Direction()
    {
        return new StoredFlightDirection
        (
            [
                new StoredFlightLeg
                (
                    new FoundLeg(new DateOnly(2027, 1, 9), new TimeOnly(8, 0), "AAA", DepartureTimeZoneId: null, new TimeOnly(11, 35), "GGG", ArrivalTimeZoneId: null, IsOvernight: false),
                    "Example Air",
                    "EX123",
                    "Example Regional",
                    "Main Cabin"
                ),
            ],
            IsOvernight: false
        );
    }
}
