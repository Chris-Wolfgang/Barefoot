using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A refresh applies what a snapshot changes and records the snapshot; a suspicious snapshot changes
/// nothing, is recorded as refused and is answered with <c>catalog.snapshot_refused</c> (Barefoot#90;
/// ADR 0017 §5 and §6).
/// </summary>
public sealed class CatalogServiceTests
{
    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");

    private static readonly AirportSnapshotEntry Bravo = new("BBB", "Bravo Field", "Bravotown", null, "Exampleland");

    private static readonly AirportSnapshotEntry Charlie = new("CCC", "Charlie Field", "Charlieton", null, "Exampleland");

    private static readonly ResortSnapshotEntry Cove = new("COV", "Sample Cove", Brand.Sandals, "Example Island", "AAA");

    private static readonly ResortSnapshotEntry Dune = new("DUN", "Sample Dune", Brand.Beaches, "Example Island", null);

    private static readonly ResortSnapshotEntry Elm = new("ELM", "Sample Elm", Brand.Sandals, "Other Island", "BBB");

    private static readonly DateTimeOffset Now = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private readonly InMemoryCatalogStore _store = new();

    private readonly CatalogService _service;



    public CatalogServiceTests()
    {
        _service = new CatalogService(_store, TestClock.At(Now));
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_airports_are_new_changed_and_gone_answers_with_the_counts()
    {
        _store.Hold(Alpha);
        _store.Hold(Bravo);
        _store.Hold(Charlie);
        var renamed = Bravo with { Name = "Bravo International" };
        var delta = Alpha with { Code = "DDD" };

        var response = await _service.RefreshAirportsAsync
        (
            new AirportSnapshot([Alpha, renamed, delta, delta with { City = "Elsewhere" }, Alpha with { Code = "EEE" }]),
            CancellationToken.None
        );

        Assert.Equal(1, response.AddedCount);
        Assert.Equal(1, response.UpdatedCount);
        Assert.Equal(1, response.DeactivatedCount);
        Assert.Equal
        (
            ["The airport DDD appears 2 times with different details. It was left untouched."],
            response.Warnings
        );
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_applied_hands_the_store_the_changes_and_what_to_record()
    {
        _store.Hold(Alpha);
        _store.Hold(Bravo);
        _store.Hold(Charlie);
        var renamed = Bravo with { Name = "Bravo International" };
        var echo = Alpha with { Code = "EEE" };

        await _service.RefreshAirportsAsync
        (
            new AirportSnapshot([Alpha, renamed, echo, Alpha with { Code = "" }]),
            CancellationToken.None
        );

        var changes = Assert.Single(_store.AirportRefreshes);
        Assert.Equal(Now, changes.ReceivedUtc);
        Assert.Equal([echo], changes.Added);
        Assert.Equal([renamed], changes.Updated);
        Assert.Equal(["CCC"], changes.Deactivated);
        Assert.Equal(1, changes.WarningCount);
        Assert.Null(changes.RefusalReason);
        Assert.Empty(_store.ResortRefreshes);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_called_twice_with_the_same_snapshot_changes_nothing_the_second_time()
    {
        var snapshot = new AirportSnapshot([Alpha, Bravo]);
        await _service.RefreshAirportsAsync(snapshot, CancellationToken.None);

        var response = await _service.RefreshAirportsAsync(snapshot, CancellationToken.None);

        Assert.Equal(new CatalogRefreshResponse(0, 0, 0, []), response with { Warnings = [] });
        Assert.Empty(response.Warnings);
        Assert.Equal(2, _store.AirportRefreshes.Count);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_the_snapshot_is_refused_throws_the_refusal()
    {
        _store.Hold(Alpha);
        _store.Hold(Bravo);
        _store.Hold(Charlie);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.RefreshAirportsAsync(new AirportSnapshot([Alpha]), CancellationToken.None)
        );

        Assert.Same(CatalogErrors.SnapshotRefused, thrown.Code);
        Assert.Equal
        (
            "The snapshot would take 2 of the 3 active airports offline, more than 50 %. Nothing was changed.",
            thrown.Message
        );
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_the_snapshot_is_refused_records_it_and_changes_nothing()
    {
        _store.Hold(Alpha);
        _store.Hold(Bravo);

        await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.RefreshAirportsAsync(new AirportSnapshot([Alpha with { Code = " " }]), CancellationToken.None)
        );

        var changes = Assert.Single(_store.AirportRefreshes);
        Assert.Equal(Now, changes.ReceivedUtc);
        Assert.Equal("The snapshot names no airports. Nothing was changed.", changes.RefusalReason);
        Assert.Equal(1, changes.WarningCount);
        Assert.Empty(changes.Added);
        Assert.Empty(changes.Updated);
        Assert.Empty(changes.Deactivated);
        Assert.All(await _store.ReadAirportsAsync(CancellationToken.None), held => Assert.True(held.IsActive));
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_given_no_snapshot_throws_and_asks_the_store_nothing()
    {
        var thrown = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => _service.RefreshAirportsAsync(null!, CancellationToken.None)
        );

        Assert.Equal("snapshot", thrown.ParamName);
        Assert.Empty(_store.AirportRefreshes);
    }



    [Fact]
    public async Task RefreshAirportsAsync_when_cancelled_throws_and_records_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _service.RefreshAirportsAsync(new AirportSnapshot([Alpha]), cancelled.Token)
        );

        Assert.Empty(_store.AirportRefreshes);
    }



    [Fact]
    public async Task RefreshResortsAsync_when_resorts_are_new_changed_and_gone_answers_with_the_counts()
    {
        _store.Hold(Alpha);
        _store.Hold(Bravo);
        _store.Hold(Cove);
        _store.Hold(Dune);
        _store.Hold(Elm);
        var moved = Dune with { GatewayAirportCode = "BBB" };
        var fern = Cove with { Code = "FRN" };

        var response = await _service.RefreshResortsAsync
        (
            new ResortSnapshot([Cove, moved, fern]),
            CancellationToken.None
        );

        Assert.Equal(1, response.AddedCount);
        Assert.Equal(1, response.UpdatedCount);
        Assert.Equal(1, response.DeactivatedCount);
        Assert.Empty(response.Warnings);
    }



    [Fact]
    public async Task RefreshResortsAsync_when_a_gateway_is_not_an_airport_of_the_catalog_does_not_update_the_resort_again()
    {
        await _service.RefreshResortsAsync(new ResortSnapshot([Cove]), CancellationToken.None);

        var again = await _service.RefreshResortsAsync(new ResortSnapshot([Cove]), CancellationToken.None);
        _store.Hold(Alpha);
        var onceTheAirportIsThere = await _service.RefreshResortsAsync(new ResortSnapshot([Cove]), CancellationToken.None);

        Assert.Equal(0, again.UpdatedCount);
        Assert.Equal(1, onceTheAirportIsThere.UpdatedCount);
    }



    [Fact]
    public async Task RefreshResortsAsync_when_applied_hands_the_store_the_changes_and_what_to_record()
    {
        _store.Hold(Cove);
        _store.Hold(Dune);
        _store.Hold(Elm, isActive: false);
        var fern = Cove with { Code = "FRN" };

        await _service.RefreshResortsAsync
        (
            new ResortSnapshot([Cove, Elm, fern, Elm with { Code = "ZZZ" }, Elm with { Code = "ZZZ", Name = "Other" }]),
            CancellationToken.None
        );

        var changes = Assert.Single(_store.ResortRefreshes);
        Assert.Equal(Now, changes.ReceivedUtc);
        Assert.Equal([fern], changes.Added);
        Assert.Equal([Elm], changes.Updated);
        Assert.Equal(["DUN"], changes.Deactivated);
        Assert.Equal(1, changes.WarningCount);
        Assert.Null(changes.RefusalReason);
        Assert.Empty(_store.AirportRefreshes);
    }



    [Fact]
    public async Task RefreshResortsAsync_when_the_snapshot_is_refused_throws_records_it_and_changes_nothing()
    {
        _store.Hold(Cove);
        _store.Hold(Dune);

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => _service.RefreshResortsAsync(new ResortSnapshot([]), CancellationToken.None)
        );

        Assert.Same(CatalogErrors.SnapshotRefused, thrown.Code);
        Assert.Equal("The snapshot names no resorts. Nothing was changed.", thrown.Message);
        var changes = Assert.Single(_store.ResortRefreshes);
        Assert.Equal(thrown.Message, changes.RefusalReason);
        Assert.Equal(0, changes.WarningCount);
        Assert.All(await _store.ReadResortsAsync(CancellationToken.None), held => Assert.True(held.IsActive));
    }



    [Fact]
    public async Task RefreshResortsAsync_when_given_no_snapshot_throws_and_asks_the_store_nothing()
    {
        var thrown = await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => _service.RefreshResortsAsync(null!, CancellationToken.None)
        );

        Assert.Equal("snapshot", thrown.ParamName);
        Assert.Empty(_store.ResortRefreshes);
    }



    [Fact]
    public void Constructor_when_given_no_store_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new CatalogService(null!, TestClock.Create()));

        Assert.Equal("store", thrown.ParamName);
    }



    [Fact]
    public void Constructor_when_given_no_clock_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => new CatalogService(_store, null!));

        Assert.Equal("clock", thrown.ParamName);
    }
}
