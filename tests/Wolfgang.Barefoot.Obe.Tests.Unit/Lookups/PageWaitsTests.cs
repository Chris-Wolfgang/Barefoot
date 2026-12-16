using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// The operator's stop reaches a page wait, and running out of time is a timeout, not a
/// cancellation (Barefoot#87).
/// </summary>
public sealed class PageWaitsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(45);

    private int _waits;



    [Fact]
    public async Task RunAsync_when_the_wait_finishes_in_time_returns_its_result()
    {
        var result = await PageWaits.RunAsync("the room list", CountedWait, Limit, TestClock.Create(), CancellationToken.None);

        Assert.Equal(19, result);
        Assert.Equal(1, _waits);
    }



    [Fact]
    public async Task RunAsync_when_time_runs_out_throws_a_timeout_that_names_the_wait()
    {
        var timeout = await Assert.ThrowsAsync<TimeoutException>(RunOutOfTimeAsync);
        Assert.Equal("Waited 45 s for the room list.", timeout.Message);
        Assert.Equal(LookupEnding.Failed, LookupEndings.Of(timeout, CancellationToken.None));
    }



    [Fact]
    public async Task RunAsync_when_the_operator_stops_cancels_the_wait_at_once()
    {
        using var stop = new CancellationTokenSource();

        var cancelled = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StopDuringWaitAsync(stop));
        Assert.Equal(LookupEnding.Cancelled, LookupEndings.Of(cancelled, stop.Token));
    }



    [Fact]
    public async Task RunAsync_when_already_stopped_does_not_start_the_wait()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => PageWaits.RunAsync("the room list", CountedWait, Limit, TestClock.Create(), new CancellationToken(canceled: true))
        );
        Assert.Equal(0, _waits);
    }



    [Fact]
    public async Task RunAsync_when_the_wait_cancels_itself_lets_that_out()
    {
        await Assert.ThrowsAsync<OperationCanceledException>
        (
            () => PageWaits.RunAsync<int>("the room list", _ => throw new OperationCanceledException(), Limit, TestClock.Create(), CancellationToken.None)
        );
    }



    [Fact]
    public async Task RunAsync_when_an_argument_is_wrong_throws()
    {
        var clock = TestClock.Create();

        await Assert.ThrowsAsync<ArgumentNullException>("what", () => PageWaits.RunAsync(null!, _ => Task.FromResult(0), Limit, clock, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("wait", () => PageWaits.RunAsync<int>("x", null!, Limit, clock, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("clock", () => PageWaits.RunAsync("x", _ => Task.FromResult(0), Limit, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>("limit", () => PageWaits.RunAsync("x", _ => Task.FromResult(0), TimeSpan.Zero, clock, CancellationToken.None));
    }



    private static async Task<int> RunOutOfTimeAsync()
    {
        var clock = TestClock.Create();
        var run = PageWaits.RunAsync("the room list", WaitForever, Limit, clock, CancellationToken.None);

        clock.Advance(Limit);

        return await run;
    }



    private static async Task<int> StopDuringWaitAsync(CancellationTokenSource stop)
    {
        var run = PageWaits.RunAsync("the room list", WaitForever, Limit, TestClock.Create(), stop.Token);

        await stop.CancelAsync();

        return await run;
    }



    private static Task<int> WaitForever(CancellationToken token)
    {
        var never = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        token.Register(() => never.TrySetCanceled(token));
        return never.Task;
    }



    private Task<int> CountedWait(CancellationToken _)
    {
        _waits++;
        return Task.FromResult(19);
    }
}
