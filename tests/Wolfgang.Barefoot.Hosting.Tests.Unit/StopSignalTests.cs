namespace Wolfgang.Barefoot.Hosting.Tests.Unit;

/// <summary>
/// The first Ctrl+C asks the work to stop; a second one lets the process end (Barefoot#87).
/// </summary>
public sealed class StopSignalTests
{
    [Fact]
    public void Token_when_nothing_was_requested_is_not_cancelled()
    {
        using var stop = new StopSignal();

        Assert.False(stop.Token.IsCancellationRequested);
    }



    [Fact]
    public void Request_when_first_cancels_the_token_and_keeps_the_process()
    {
        using var stop = new StopSignal();

        Assert.True(stop.Request());
        Assert.True(stop.Token.IsCancellationRequested);
    }



    [Fact]
    public void Request_when_asked_again_lets_the_process_end()
    {
        using var stop = new StopSignal();
        stop.Request();

        Assert.False(stop.Request());
        Assert.False(stop.Request());
        Assert.True(stop.Token.IsCancellationRequested);
    }



    [Fact]
    public async Task Request_when_many_come_at_once_keeps_the_process_for_exactly_one()
    {
        using var stop = new StopSignal();
        using var start = new ManualResetEventSlim();

        var requests = Enumerable
            .Range(0, 16)
            .Select
            (
                _ => Task.Run
                (
                    () =>
                    {
                        start.Wait();
                        return stop.Request();
                    }
                )
            )
            .ToList();
        start.Set();

        var kept = await Task.WhenAll(requests);

        Assert.Single(kept, keep => keep);
    }
}
