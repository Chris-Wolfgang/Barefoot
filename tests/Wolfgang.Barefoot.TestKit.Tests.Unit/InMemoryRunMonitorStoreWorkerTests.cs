using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRunMonitorStoreWorkerTests
{
    private readonly InMemoryRunMonitorStore _store = new();



    [Fact]
    public async Task ReadLastWorkerAsync_when_a_worker_is_held_answers_it_and_otherwise_nothing()
    {
        var worker = new LastWorker("scraper-home", "1.2.0", new DateTimeOffset(2026, 12, 1, 6, 0, 0, TimeSpan.Zero));

        var before = await _store.ReadLastWorkerAsync(CancellationToken.None);
        _store.LastWorker = worker;

        Assert.Null(before);
        Assert.Same(worker, await _store.ReadLastWorkerAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ReadLastWorkerAsync_when_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ReadLastWorkerAsync(cancelled.Token));
    }
}
