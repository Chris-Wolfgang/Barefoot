using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryCatalogStoreTests
{
    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");

    private static readonly AirportSnapshotEntry Bravo = new("BBB", "Bravo Field", "Bravotown", null, "Exampleland");

    private static readonly ResortSnapshotEntry Cove = new("COV", "Sample Cove", Brand.Sandals, "Example Island", "AAA");

    private static readonly ResortSnapshotEntry Dune = new("DUN", "Sample Dune", Brand.Beaches, "Example Island", null);

    private static readonly DateTimeOffset Received = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryCatalogStore _store = new();



    [Fact]
    public async Task ReadAirportsAsync_when_nothing_is_held_gives_nothing_and_so_does_ReadResortsAsync()
    {
        Assert.Empty(await _store.ReadAirportsAsync(CancellationToken.None));
        Assert.Empty(await _store.ReadResortsAsync(CancellationToken.None));
    }



    [Fact]
    public async Task Hold_when_given_airports_keeps_them_in_code_order_with_their_state()
    {
        _store.Hold(Bravo, isActive: false);
        _store.Hold(Alpha);

        var held = await _store.ReadAirportsAsync(CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<AirportSnapshotEntry>(Alpha, IsActive: true), new CatalogEntry<AirportSnapshotEntry>(Bravo, IsActive: false)],
            held
        );
        Assert.Empty(await _store.ReadResortsAsync(CancellationToken.None));
    }



    [Fact]
    public async Task Hold_when_given_resorts_keeps_them_in_code_order_with_their_state()
    {
        _store.Hold(Alpha);
        _store.Hold(Dune, isActive: false);
        _store.Hold(Cove);

        var held = await _store.ReadResortsAsync(CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<ResortSnapshotEntry>(Cove, IsActive: true), new CatalogEntry<ResortSnapshotEntry>(Dune, IsActive: false)],
            held
        );
    }



    [Fact]
    public async Task Hold_when_a_gateway_is_not_a_held_airport_keeps_the_resort_without_a_gateway_until_it_is_written_again()
    {
        var withoutGateway = new CatalogEntry<ResortSnapshotEntry>(Cove with { GatewayAirportCode = null }, IsActive: true);
        _store.Hold(Cove);

        var before = await _store.ReadResortsAsync(CancellationToken.None);
        _store.Hold(Alpha);
        var onceTheAirportIsHeld = await _store.ReadResortsAsync(CancellationToken.None);
        _store.Hold(Cove);
        var writtenAgain = await _store.ReadResortsAsync(CancellationToken.None);

        Assert.Equal([withoutGateway], before);
        Assert.Equal([withoutGateway], onceTheAirportIsHeld);
        Assert.Equal([new CatalogEntry<ResortSnapshotEntry>(Cove, IsActive: true)], writtenAgain);
    }



    [Fact]
    public async Task ApplyAsync_when_a_gateway_is_not_a_held_airport_keeps_the_resort_without_a_gateway()
    {
        var changes = new CatalogChanges<ResortSnapshotEntry>(Received, [Cove], [], [], 0, RefusalReason: null);

        await _store.ApplyAsync(changes, CancellationToken.None);

        Assert.Equal
        (
            [new CatalogEntry<ResortSnapshotEntry>(Cove with { GatewayAirportCode = null }, IsActive: true)],
            await _store.ReadResortsAsync(CancellationToken.None)
        );
        Assert.Equal([changes], _store.ResortRefreshes);
    }



    [Fact]
    public async Task Hold_when_the_code_is_held_already_replaces_the_entry()
    {
        _store.Hold(Alpha);
        _store.Hold(Alpha with { Name = "Other" }, isActive: false);
        _store.Hold(Cove);
        _store.Hold(Cove with { Name = "Other" }, isActive: false);

        var airport = Assert.Single(await _store.ReadAirportsAsync(CancellationToken.None));
        var resort = Assert.Single(await _store.ReadResortsAsync(CancellationToken.None));

        Assert.Equal(new CatalogEntry<AirportSnapshotEntry>(Alpha with { Name = "Other" }, IsActive: false), airport);
        Assert.Equal(new CatalogEntry<ResortSnapshotEntry>(Cove with { Name = "Other" }, IsActive: false), resort);
    }



    [Fact]
    public async Task ReadAirportsAsync_when_called_gives_a_copy_that_a_later_change_does_not_touch()
    {
        _store.Hold(Alpha);
        _store.Hold(Cove);

        var airports = await _store.ReadAirportsAsync(CancellationToken.None);
        var resorts = await _store.ReadResortsAsync(CancellationToken.None);
        _store.Hold(Bravo);
        _store.Hold(Dune);

        Assert.Single(airports);
        Assert.Single(resorts);
    }



    [Fact]
    public async Task ApplyAsync_when_given_airport_changes_adds_updates_and_deactivates()
    {
        _store.Hold(Alpha, isActive: false);
        _store.Hold(Bravo);
        var renamed = Alpha with { Name = "Alpha International" };
        var charlie = Alpha with { Code = "CCC" };

        await _store.ApplyAsync
        (
            new CatalogChanges<AirportSnapshotEntry>(Received, [charlie], [renamed], ["BBB"], 0, RefusalReason: null),
            CancellationToken.None
        );

        Assert.Equal
        (
            [
                new CatalogEntry<AirportSnapshotEntry>(renamed, IsActive: true),
                new CatalogEntry<AirportSnapshotEntry>(Bravo, IsActive: false),
                new CatalogEntry<AirportSnapshotEntry>(charlie, IsActive: true),
            ],
            await _store.ReadAirportsAsync(CancellationToken.None)
        );
    }



    [Fact]
    public async Task ApplyAsync_when_given_resort_changes_adds_updates_and_deactivates()
    {
        _store.Hold(Alpha);
        _store.Hold(Cove, isActive: false);
        _store.Hold(Dune);
        var renamed = Cove with { Name = "Sample Cove Resort" };
        var elm = Cove with { Code = "ELM" };

        await _store.ApplyAsync
        (
            new CatalogChanges<ResortSnapshotEntry>(Received, [elm], [renamed], ["DUN"], 0, RefusalReason: null),
            CancellationToken.None
        );

        Assert.Equal
        (
            [
                new CatalogEntry<ResortSnapshotEntry>(renamed, IsActive: true),
                new CatalogEntry<ResortSnapshotEntry>(Dune, IsActive: false),
                new CatalogEntry<ResortSnapshotEntry>(elm, IsActive: true),
            ],
            await _store.ReadResortsAsync(CancellationToken.None)
        );
    }



    [Fact]
    public async Task ApplyAsync_when_called_keeps_each_set_of_changes_oldest_first()
    {
        var first = new CatalogChanges<AirportSnapshotEntry>(Received, [Alpha], [], [], 2, RefusalReason: null);
        var second = new CatalogChanges<AirportSnapshotEntry>(Received.AddDays(1), [], [], [], 0, "Refused.");
        var resorts = new CatalogChanges<ResortSnapshotEntry>(Received, [Cove], [], [], 1, RefusalReason: null);

        await _store.ApplyAsync(first, CancellationToken.None);
        await _store.ApplyAsync(second, CancellationToken.None);
        await _store.ApplyAsync(resorts, CancellationToken.None);

        Assert.Equal([first, second], _store.AirportRefreshes);
        Assert.Equal([resorts], _store.ResortRefreshes);
    }



    [Fact]
    public async Task ApplyAsync_when_cancelled_throws_and_changes_and_keeps_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var airports = new CatalogChanges<AirportSnapshotEntry>(Received, [Alpha], [], [], 0, RefusalReason: null);
        var resorts = new CatalogChanges<ResortSnapshotEntry>(Received, [Cove], [], [], 0, RefusalReason: null);

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ApplyAsync(airports, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ApplyAsync(resorts, cancelled.Token));

        Assert.Empty(_store.AirportRefreshes);
        Assert.Empty(_store.ResortRefreshes);
        Assert.Empty(await _store.ReadAirportsAsync(CancellationToken.None));
        Assert.Empty(await _store.ReadResortsAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadAirportsAsync_when_cancelled_throws_and_so_does_ReadResortsAsync()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadAirportsAsync(cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadResortsAsync(cancelled.Token));
    }



    [Fact]
    public async Task ApplyAsync_when_given_no_changes_throws()
    {
        var airports = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => _store.ApplyAsync((CatalogChanges<AirportSnapshotEntry>)null!, CancellationToken.None)
        );
        var resorts = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => _store.ApplyAsync((CatalogChanges<ResortSnapshotEntry>)null!, CancellationToken.None)
        );

        Assert.Equal("changes", airports.ParamName);
        Assert.Equal("changes", resorts.ParamName);
    }



    [Fact]
    public void Hold_when_given_no_entry_throws()
    {
        var airport = Assert.Throws<ArgumentNullException>(() => _store.Hold((AirportSnapshotEntry)null!));
        var resort = Assert.Throws<ArgumentNullException>(() => _store.Hold((ResortSnapshotEntry)null!));

        Assert.Equal("facts", airport.ParamName);
        Assert.Equal("facts", resort.ParamName);
    }



    [Fact]
    public async Task ApplyAsync_when_an_added_code_is_held_already_throws_and_changes_nothing()
    {
        _store.Hold(Alpha);
        var changes = new CatalogChanges<AirportSnapshotEntry>(Received, [Bravo, Alpha with { Name = "Other" }], [], [], 0, RefusalReason: null);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.ApplyAsync(changes, CancellationToken.None));

        Assert.Contains("'AAA'", thrown.Message, StringComparison.Ordinal);
        Assert.Equal([new CatalogEntry<AirportSnapshotEntry>(Alpha, IsActive: true)], await _store.ReadAirportsAsync(CancellationToken.None));
        Assert.Empty(_store.AirportRefreshes);
    }



    [Fact]
    public async Task ApplyAsync_when_an_updated_code_is_not_held_throws_and_changes_nothing()
    {
        var changes = new CatalogChanges<ResortSnapshotEntry>(Received, [], [Dune], [], 0, RefusalReason: null);

        var thrown = await Assert.ThrowsAsync<KeyNotFoundException>(() => _store.ApplyAsync(changes, CancellationToken.None));

        Assert.Contains("'DUN'", thrown.Message, StringComparison.Ordinal);
        Assert.Empty(await _store.ReadResortsAsync(CancellationToken.None));
        Assert.Empty(_store.ResortRefreshes);
    }
}
