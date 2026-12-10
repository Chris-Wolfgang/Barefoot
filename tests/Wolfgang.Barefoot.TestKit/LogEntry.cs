using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>One entry a <see cref="RecordingLogger"/> kept.</summary>
/// <param name="Level">The level it was logged at.</param>
/// <param name="Message">The message, formatted.</param>
/// <param name="Exception">The exception logged with it, if any.</param>
public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
