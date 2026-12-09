using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class RecordingLoggerTests
{
    [Fact]
    public void Log_when_called_keeps_each_entry_in_order()
    {
        var logger = new RecordingLogger();
        var failure = new InvalidOperationException("down");

        logger.LogInformation("first {Number}", 1);
        logger.LogWarning(failure, "second");

        Assert.Collection
        (
            logger.Entries,
            first =>
            {
                Assert.Equal(LogLevel.Information, first.Level);
                Assert.Equal("first 1", first.Message);
                Assert.Null(first.Exception);
            },
            second =>
            {
                Assert.Equal(LogLevel.Warning, second.Level);
                Assert.Equal("second", second.Message);
                Assert.Same(failure, second.Exception);
            }
        );
    }



    [Fact]
    public void Log_when_given_no_formatter_throws()
    {
        var logger = new RecordingLogger();

        Assert.Throws<ArgumentNullException>("formatter", () => logger.Log(LogLevel.Information, default, "state", null, null!));
    }



    [Theory]
    [InlineData(LogLevel.Trace, true)]
    [InlineData(LogLevel.Critical, true)]
    [InlineData(LogLevel.None, false)]
    public void IsEnabled_when_asked_is_true_for_every_level_but_None(LogLevel level, bool expected)
    {
        Assert.Equal(expected, new RecordingLogger().IsEnabled(level));
    }



    [Fact]
    public void BeginScope_when_called_keeps_no_scope()
    {
        Assert.Null(new RecordingLogger().BeginScope("scope"));
    }
}
