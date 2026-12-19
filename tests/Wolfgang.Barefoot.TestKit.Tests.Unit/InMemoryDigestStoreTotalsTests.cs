using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory digest store keeps the totals of a search's part of a run, the latest in place of
/// any before, and only for a search held in the run (Barefoot#828).
/// </summary>
public sealed class InMemoryDigestStoreTotalsTests
{
    private static readonly Guid RunId = Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d6");

    private static readonly Guid Mine = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e60");

    private static readonly Guid Theirs = Guid.Parse("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f61");

    private readonly InMemoryDigestStore _store = new();



    [Fact]
    public async Task StoreTotalsAsync_when_the_search_is_held_keeps_the_latest_totals()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Aggregated);
        var first = new PartTotals(1_200m, -50m, SearchVersion: 3);
        var second = new PartTotals(1_100m, ChangeAmount: null, SearchVersion: 4);

        Assert.True(await _store.StoreTotalsAsync(RunId, Mine, first, CancellationToken.None));
        Assert.True(await _store.StoreTotalsAsync(RunId, Mine, second, CancellationToken.None));
        Assert.Same(second, _store.TotalsOf(RunId, Mine));
    }



    [Fact]
    public async Task StoreTotalsAsync_when_the_search_is_not_held_stores_nothing()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Aggregated);

        Assert.False(await _store.StoreTotalsAsync(RunId, Theirs, new PartTotals(1m, 1m, 1), CancellationToken.None));
        Assert.Null(_store.TotalsOf(RunId, Theirs));
        Assert.Null(_store.TotalsOf(RunId, Mine));
    }



    [Fact]
    public async Task StoreTotalsAsync_when_the_totals_are_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>
        (
            "totals",
            () => _store.StoreTotalsAsync(RunId, Mine, null!, CancellationToken.None)
        );
    }



    [Fact]
    public async Task StoreTotalsAsync_when_cancelled_throws()
    {
        _store.Hold(RunId, Mine, SearchRunStage.Aggregated);

        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => _store.StoreTotalsAsync(RunId, Mine, new PartTotals(1m, 1m, 1), new CancellationToken(canceled: true))
        );
        Assert.Null(_store.TotalsOf(RunId, Mine));
    }
}
