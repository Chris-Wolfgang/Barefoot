using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// One line a run of <c>bf</c> logged: its level, its text, and the exception logged with it.
/// </summary>
internal sealed record LoggedLine(LogLevel Level, string Message, Exception? Exception);
