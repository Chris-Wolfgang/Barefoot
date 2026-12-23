using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class RecordingLoggerProviderTests
{
    [Fact]
    public void CreateLogger_when_called_for_two_categories_returns_the_one_recording_logger()
    {
        using var provider = new RecordingLoggerProvider();

        var first = provider.CreateLogger("First");
        var second = provider.CreateLogger("Second");

        Assert.Same(provider.Logger, first);
        Assert.Same(provider.Logger, second);
    }



    [Fact]
    public void Logger_when_a_factory_logs_through_the_provider_keeps_the_entry()
    {
        using var provider = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(provider));

        factory
            .CreateLogger("Category")
            .LogError("failed {Number}", 1);

        var entry = Assert.Single(provider.Logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("failed 1", entry.Message);
    }
}
