using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary>
/// The in-memory store gives the timed runs in the real store's order: the latest start first, then
/// the higher id first, whatever order they were held in (Barefoot#969).
/// </summary>
public sealed class InMemoryRunMonitorStoreTimedOrderTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private readonly InMemoryRunMonitorStore _store = new();



    [Fact]
    public async Task ListTimedAsync_when_runs_are_held_out_of_order_gives_the_latest_start_first()
    {
        var first = Started(Guid.Parse("00000000-0000-0000-0000-000000000003"), Now);
        var second = Started(Guid.Parse("00000000-0000-0000-0000-000000000001"), Now.AddMinutes(1));
        var third = Started(Guid.Parse("00000000-0000-0000-0000-000000000002"), Now.AddMinutes(2));
        _store.Hold(second);
        _store.Hold(third);
        _store.Hold(first);

        var timed = await _store.ListTimedAsync(3, CancellationToken.None);

        Assert.Equal([third, second, first], timed);
    }



    [Fact]
    public async Task ListTimedAsync_when_runs_start_together_gives_the_higher_id_first()
    {
        var lower = Started(Guid.Parse("00000000-0000-0000-0000-000000000001"), Now);
        var higher = Started(Guid.Parse("00000000-0000-0000-0000-000000000002"), Now);
        _store.Hold(lower);
        _store.Hold(higher);

        var timed = await _store.ListTimedAsync(2, CancellationToken.None);

        Assert.Equal([higher, lower], timed);
    }



    private static PastRun Started(Guid id, DateTimeOffset startedUtc)
    {
        return new PastRun
        (
            id,
            "schedule",
            RunStatus.Complete,
            startedUtc,
            ResumedUtc: null,
            startedUtc.AddHours(1),
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(1, 1, 0),
            new WorkProgress(0, 0, 0),
            SentDigestCount: 0,
            FailedDigestCount: 0
        );
    }
}
