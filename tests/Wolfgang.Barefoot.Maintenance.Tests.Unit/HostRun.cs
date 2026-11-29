using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Extensions.Logging.InMemoryLogger;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// One run of <c>bf-maint</c> in this process: its exit code, what it wrote to each stream, and what
/// it logged, in order. The log is held in memory; where a logged line ends up is the business of
/// <c>HostLog</c> and its own tests.
/// </summary>
internal sealed record HostRun(ExitCode ExitCode, string Output, string Error, IReadOnlyList<LoggedLine> Logged)
{
    /// <summary>
    /// A role script for a server that cannot make the user: it asks, is told no, and runs nothing.
    /// SQLite can run it, which it cannot do with the script for SQL Server.
    /// </summary>
    public static readonly RoleScript NoRoles = new("SELECT 0 AS \"Value\"", [], "not this kind of server");



    /// <summary>A catalog query that finds nothing in the database.</summary>
    public const string NoCatalog = "SELECT 'nothing' AS \"Value\" WHERE 1 = 0";



    /// <summary>
    /// The message of the one error the run logged.
    /// </summary>
    public string LoggedError => Logged
        .Single(line => line.Level == LogLevel.Error)
        .Message;



    /// <summary>
    /// Runs <see cref="MaintenanceHost"/> with <paramref name="args"/> and captures both streams and
    /// the log.
    /// </summary>
    public static async Task<HostRun> StartAsync
    (
        string[] args,
        IConfiguration configuration,
        Func<string, BarefootDbContext> openContext,
        CancellationToken cancellationToken = default,
        Func<BarefootDbContext>? offlineContext = null,
        RoleScript? roles = null,
        string scriptPreamble = "",
        string catalogQuery = NoCatalog,
        TimeProvider? clock = null,
        Func<Exception, IEnumerable<int>>? errorNumbersOf = null
    )
    {
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);

        using var provider = new InMemoryLoggerProvider();

        var exitCode = await MaintenanceHost.RunAsync
        (
            args,
            output,
            error,
            provider.CreateLogger(Program.HostName),
            clock ?? TestClock.Create(),
            configuration,
            openContext,
            errorNumbersOf ?? SqlServerDatabase.ErrorNumbers,
            offlineContext ?? SqlServerDatabase.Offline,
            roles ?? NoRoles,
            scriptPreamble,
            catalogQuery,
            cancellationToken
        );

        return new HostRun
        (
            (ExitCode)exitCode,
            output.ToString(),
            error.ToString(),
            provider
                .LogEntries
                .Select(entry => new LoggedLine(entry.LogLevel, entry.Formatter(entry.State, entry.Exception), entry.Exception))
                .ToList()
        );
    }
}
