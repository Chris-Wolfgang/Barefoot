namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

/// <summary><see cref="RecordingErrorBoundaryLogger"/>: it keeps what it is given, in order.</summary>
public sealed class RecordingErrorBoundaryLoggerTests
{
    [Fact]
    public async Task LogErrorAsync_when_called_keeps_the_exceptions_in_order()
    {
        var log = new RecordingErrorBoundaryLogger();
        var first = new InvalidOperationException("first");
        var second = new InvalidOperationException("second");

        await log.LogErrorAsync(first);
        await log.LogErrorAsync(second);

        Assert.Equal([first, second], log.Logged);
    }
}
