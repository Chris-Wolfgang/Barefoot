using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// One line a run of <c>bf-maint</c> logged: its level, its text, and the exception logged with it.
/// </summary>
internal sealed record LoggedLine(LogLevel Level, string Message, Exception? Exception);
