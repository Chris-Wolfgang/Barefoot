using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class InMemoryRunMonitorStoreTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 23, 30, 0, TimeSpan.Zero);

    private static readonly PageQuery Query = new(RunLists.Latest, 25, Cursor: null);

    private readonly InMemoryRunMonitorStore _store = new();



    [Fact]
    public async Task ReadCurrentAsync_when_a_run_is_set_gives_it()
    {
        Assert.Null(await _store.ReadCurrentAsync(CancellationToken.None));

        var current = new RunProgressResponse
        (
            Guid.Parse("6a718293-a4b5-4c6d-97ef-8091a2b3c4d5"),
            "schedule",
            Now,
            WorkerName: null,
            LastClaimUtc: null,
            new WorkProgress(0, 1, 0),
            new WorkProgress(0, 0, 0),
            []
        );
        _store.Current = current;

        Assert.Same(current, await _store.ReadCurrentAsync(CancellationToken.None));
    }



    [Fact]
    public async Task ListHistoryAsync_when_runs_are_held_gives_them_in_order_and_records_the_query()
    {
        var first = Past("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f");
        var second = Past("8c93a4b5-c6d7-4e8f-b90a-1b2c3d4e5f60");
        _store.Hold(first);
        _store.Hold(second);

        var page = await _store.ListHistoryAsync(Query, CancellationToken.None);

        Assert.Equal([first, second], page.Items);
        Assert.Equal(2, page.TotalCount);
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Null(page.NextCursor);
        Assert.Null(page.PreviousCursor);
        Assert.Same(Query, _store.LastQuery);
    }



    [Fact]
    public async Task ListHistoryAsync_when_an_argument_is_null_or_the_call_is_cancelled_throws()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        Assert.Throws<ArgumentNullException>("run", () => _store.Hold(null!));
        await Assert.ThrowsAsync<ArgumentNullException>("query", () => _store.ListHistoryAsync(null!, CancellationToken.None));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ListHistoryAsync(Query, cancelled.Token));
        await Assert.ThrowsAsync<OperationCanceledException>(() => _store.ReadCurrentAsync(cancelled.Token));
        Assert.Null(_store.LastQuery);
    }



    private static PastRun Past(string id)
    {
        return new PastRun
        (
            Guid.Parse(id),
            "schedule",
            RunStatus.Complete,
            Now,
            ResumedUtc: null,
            Now.AddHours(1),
            WorkedSecondsBeforeResume: 0,
            AbortReason: null,
            new WorkProgress(1, 1, 0),
            new WorkProgress(0, 0, 0),
            SentDigestCount: 0,
            FailedDigestCount: 0
        );
    }
}
