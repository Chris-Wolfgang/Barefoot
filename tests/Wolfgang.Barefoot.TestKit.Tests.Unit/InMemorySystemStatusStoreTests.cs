using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemorySystemStatusStoreTests
{
    private readonly InMemorySystemStatusStore _store = new();



    [Fact]
    public async Task ReadCountsAsync_when_called_answers_the_counts_held_and_records_the_month_start()
    {
        var start = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var counts = new DashboardCounts(1, 2, 3, 4, 5, 6);
        var before = await _store.ReadCountsAsync(start, CancellationToken.None);
        _store.Counts = counts;

        var after = await _store.ReadCountsAsync(start, CancellationToken.None);

        Assert.Equal(new DashboardCounts(0, 0, 0, 0, 0, 0), before);
        Assert.Same(counts, after);
        Assert.Equal(start, _store.LastMonthStartUtc);
    }



    [Fact]
    public async Task ReadCountsAsync_when_cancelled_throws_and_records_nothing()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _store.ReadCountsAsync(DateTimeOffset.UnixEpoch, cancelled.Token));
        Assert.Null(_store.LastMonthStartUtc);
    }
}
