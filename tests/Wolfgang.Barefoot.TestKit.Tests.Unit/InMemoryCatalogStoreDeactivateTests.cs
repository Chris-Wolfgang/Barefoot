using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryCatalogStoreDeactivateTests
{
    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");

    private static readonly AirportSnapshotEntry Bravo = new("BBB", "Bravo Field", "Bravotown", null, "Exampleland");

    private static readonly AirportSnapshotEntry Charlie = new("CCC", "Charlie Field", "Charlieton", null, "Exampleland");

    private static readonly DateTimeOffset Received = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryCatalogStore _store = new();



    [Fact]
    public async Task ApplyAsync_when_a_deactivated_code_is_not_held_throws_and_changes_nothing()
    {
        _store.Hold(Alpha);
        _store.Hold(Charlie);
        var changes = new CatalogChanges<AirportSnapshotEntry>
        (
            Received,
            [Bravo],
            [Alpha with { Name = "Renamed" }],
            ["CCC", "ZZZ"],
            0,
            RefusalReason: null
        );

        var thrown = await Assert.ThrowsAsync<KeyNotFoundException>(() => _store.ApplyAsync(changes, CancellationToken.None));

        Assert.Contains("'ZZZ'", thrown.Message, StringComparison.Ordinal);
        Assert.Equal
        (
            [new CatalogEntry<AirportSnapshotEntry>(Alpha, IsActive: true), new CatalogEntry<AirportSnapshotEntry>(Charlie, IsActive: true)],
            await _store.ReadAirportsAsync(CancellationToken.None)
        );
        Assert.Empty(_store.AirportRefreshes);
    }



    [Fact]
    public async Task ApplyAsync_when_a_deactivated_code_is_added_in_the_same_changes_keeps_it_inactive()
    {
        var changes = new CatalogChanges<AirportSnapshotEntry>(Received, [Bravo], [], ["BBB"], 0, RefusalReason: null);

        await _store.ApplyAsync(changes, CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<AirportSnapshotEntry>(Bravo, IsActive: false)],
            await _store.ReadAirportsAsync(CancellationToken.None)
        );
    }
}
