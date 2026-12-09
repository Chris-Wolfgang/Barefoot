using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// A logger that keeps what it is given, in order, so a test can read what code logged and at which
/// level. Every level but <see cref="LogLevel.None"/> is enabled; scopes are not kept.
/// </summary>
public sealed class RecordingLogger : ILogger
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();



    /// <summary>What has been logged, oldest first.</summary>
    public IReadOnlyList<LogEntry> Entries => [.. _entries];



    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }



    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel != LogLevel.None;
    }



    /// <inheritdoc/>
    public void Log<TState>
    (
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter
    )
    {
        ArgumentNullException.ThrowIfNull(formatter);

        _entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception));
    }
}
