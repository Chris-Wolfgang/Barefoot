using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// Only the operator's cancellation is a cancellation, and closing a page never hides the lookup's
/// error (Barefoot#87).
/// </summary>
public sealed class LookupEndingsTests
{
    [Fact]
    public void Of_when_the_operator_cancelled_is_cancelled()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Equal(LookupEnding.Cancelled, LookupEndings.Of(new OperationCanceledException(stop.Token), stop.Token));
        Assert.Equal(LookupEnding.Cancelled, LookupEndings.Of(new TaskCanceledException(), stop.Token));
    }



    [Fact]
    public void Of_when_a_wait_was_cancelled_without_the_operator_is_a_failure()
    {
        Assert.Equal(LookupEnding.Failed, LookupEndings.Of(new TaskCanceledException(), CancellationToken.None));
        Assert.Equal(LookupEnding.Failed, LookupEndings.Of(new OperationCanceledException(), CancellationToken.None));
    }



    [Fact]
    public void Of_when_the_lookup_timed_out_is_a_failure_even_after_the_operator_cancelled()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Equal(LookupEnding.Failed, LookupEndings.Of(new TimeoutException(), stop.Token));
        Assert.Equal(LookupEnding.Failed, LookupEndings.Of(new InvalidOperationException(), stop.Token));
    }



    [Fact]
    public void Of_when_there_is_no_exception_throws()
    {
        Assert.Throws<ArgumentNullException>("exception", () => LookupEndings.Of(null!, CancellationToken.None));
    }



    [Fact]
    public async Task RunThenCloseAsync_when_the_lookup_succeeds_closes_and_returns_its_result()
    {
        var closed = 0;

        var result = await LookupEndings.RunThenCloseAsync
        (
            () => Task.FromResult(42),
            () =>
            {
                closed++;
                return ValueTask.CompletedTask;
            }
        );

        Assert.Equal(42, result);
        Assert.Equal(1, closed);
    }



    [Fact]
    public async Task RunThenCloseAsync_when_the_lookup_and_the_close_both_fail_keeps_the_lookup_s_error()
    {
        var lookupError = new TimeoutException("the room list never loaded");

        var thrown = await Assert.ThrowsAsync<TimeoutException>
        (
            () => LookupEndings.RunThenCloseAsync<int>
            (
                () => throw lookupError,
                () => throw new InvalidOperationException("the page was already closed")
            )
        );

        Assert.Same(lookupError, thrown);
    }



    [Fact]
    public async Task RunThenCloseAsync_when_the_lookup_fails_still_closes()
    {
        var closed = 0;

        await Assert.ThrowsAsync<TimeoutException>
        (
            () => LookupEndings.RunThenCloseAsync<int>
            (
                () => throw new TimeoutException(),
                () =>
                {
                    closed++;
                    return ValueTask.CompletedTask;
                }
            )
        );

        Assert.Equal(1, closed);
    }



    [Fact]
    public async Task RunThenCloseAsync_when_only_the_close_fails_throws_the_close_s_error()
    {
        await Assert.ThrowsAsync<InvalidOperationException>
        (
            () => LookupEndings.RunThenCloseAsync
            (
                () => Task.FromResult(1),
                () => throw new InvalidOperationException()
            )
        );
    }



    [Fact]
    public async Task RunThenCloseAsync_when_an_argument_is_missing_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("lookup", () => LookupEndings.RunThenCloseAsync<int>(null!, () => ValueTask.CompletedTask));
        await Assert.ThrowsAsync<ArgumentNullException>("close", () => LookupEndings.RunThenCloseAsync(() => Task.FromResult(1), null!));
    }
}
