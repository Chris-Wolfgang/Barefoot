using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A logger provider that hands every category the same <see cref="RecordingLogger"/>, so a test
/// can read what a whole host logged, in order.
/// </summary>
public sealed class RecordingLoggerProvider : ILoggerProvider
{
    /// <summary>The logger every category writes to.</summary>
    public RecordingLogger Logger { get; } = new();



    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName)
    {
        return Logger;
    }



    /// <inheritdoc/>
    public void Dispose()
    {
    }
}
