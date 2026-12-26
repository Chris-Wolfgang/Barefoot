using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory store gives the held runs that are timed, as many as asked for (Barefoot#812).
/// </summary>
public sealed class InMemoryRunMonitorStoreTimedTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunMonitorStore _store = new();



    [Fact]
    public async Task ListTimedAsync_when_runs_are_held_gives_the_finished_ones_with_work_up_to_the_count()
    {
        // Each run starts a minute after the one held before it; the latest come first.
        var beyond = Past(Now, Now.AddHours(1), lookups: 1, flightSets: 1);
        var lookedUp = Past(Now.AddMinutes(1), Now.AddHours(1), lookups: 1, flightSets: 0);
        var flown = Past(Now.AddMinutes(2), Now.AddHours(1), lookups: 0, flightSets: 1);
        var unfinished = Past(Now.AddMinutes(3), finishedUtc: null, lookups: 1, flightSets: 0);
        var idle = Past(Now.AddMinutes(4), Now.AddHours(1), lookups: 0, flightSets: 0);
        _store.Hold(beyond);
        _store.Hold(lookedUp);
        _store.Hold(flown);
        _store.Hold(unfinished);
        _store.Hold(idle);

        Assert.Null(_store.LastTimedCount);

        var timed = await _store.ListTimedAsync(2, CancellationToken.None);

        Assert.Equal([flown, lookedUp], timed);
        Assert.Equal(2, _store.LastTimedCount);
    }



    [Fact]
    public async Task ListTimedAsync_when_the_count_is_below_one_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("count", () => _store.ListTimedAsync(0, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListTimedAsync(1, cancelled.Token));
        Assert.Null(_store.LastTimedCount);
    }



    private static PastRun Past(DateTimeOffset startedUtc, DateTimeOffset? finishedUtc, int lookups, int flightSets)
    {
        return new PastRun
        (
            Guid.NewGuid(),
            "schedule",
            RunStatus.Complete,
            startedUtc,
            ResumedUtc: null,
            finishedUtc,
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(lookups, lookups, 0),
            new WorkProgress(flightSets, flightSets, 0),
            SentDigestCount: 0,
            FailedDigestCount: 0
        );
    }
}
