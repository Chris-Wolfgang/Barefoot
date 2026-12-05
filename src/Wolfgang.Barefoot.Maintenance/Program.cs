using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Hosting;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// The entry point of <c>bf-maint</c>. It reads the configuration, starts the log, hands the host the
/// console's two streams and SQL Server, and returns the host's exit code.
/// </summary>
internal static class Program
{
    /// <summary>The name of the executable, which names the log file and the logger.</summary>
    internal const string HostName = "bf-maint";



    internal static Task<int> Main(string[] args)
    {
        return RunAsync(args, LogFolder.Default());
    }



    /// <summary>
    /// Runs one command line with the log file in <paramref name="logFolder"/>.
    /// </summary>
    /// <param name="args">The command line, without the name of the executable.</param>
    /// <param name="logFolder">The folder the log file goes in.</param>
    /// <returns>
    /// The host's exit code. Whatever fails before the host can answer, such as a configuration file
    /// that cannot be read or a log that cannot start, is one line on the error stream and
    /// <see cref="ExitCode.Failed"/> (docs/MIGRATE.md, Output and logging).
    /// </returns>
    internal static async Task<int> RunAsync(string[] args, string logFolder)
    {
        try
        {
            return await RunHostAsync(args, logFolder).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Nothing is above this method: an exception that leaves it ends the process with a stack dump and a code outside the exit-code table.
        catch (Exception exception)
#pragma warning restore CA1031
        {
#pragma warning disable RS0030 // The host that owns the streams did not start, so only the console is left to say why.
            await Console
                .Error
                .WriteLineAsync($"bf-maint could not start: {exception.Message}")
                .ConfigureAwait(false);
#pragma warning restore RS0030

            return (int)ExitCode.Failed;
        }
    }



    private static async Task<int> RunHostAsync(string[] args, string logFolder)
    {
        var configuration = new ConfigurationBuilder()
            .AddUserSecrets(typeof(Program).Assembly, optional: true)
            .AddEnvironmentVariables()
            .Build();

#pragma warning disable RS0030 // Only Program names Console and the system clock: it passes them to the log and the host, which use what they are handed.
        using var log = HostLog.Start
        (
            new HostLogOptions(HostName, logFolder, TimeProvider.System)
        );

        return await MaintenanceHost
            .RunAsync
            (
                args,
                Console.Out,
                Console.Error,
                log
                    .Factory
                    .CreateLogger(HostName),
                TimeProvider.System,
                configuration,
                connectionString => SqlServerDatabase.Open(connectionString, TimeProvider.System),
                SqlServerDatabase.ErrorNumbers,
                SqlServerDatabase.Offline,
                SqlServerDatabase.Roles,
                SqlServerDatabase.ScriptPreamble,
                SqlServerDatabase.CatalogQuery
            )
            .ConfigureAwait(false);
#pragma warning restore RS0030
    }
}
