using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Hosting;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The entry point of <c>bf-scraper</c>. It reads the configuration, starts the log, hands the host the
/// console's two streams and the network, and returns the host's exit code.
/// </summary>
internal static class Program
{
    /// <summary>The name of the executable, which names the log file and the logger.</summary>
    internal const string HostName = "bf-scraper";



    // Stryker disable once Block : Main only hands the command line to RunAsync, which the tests call; running Main from a test would write to the user's own log folder.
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
    /// The host's exit code. Whatever fails before the host can answer, such as a log that cannot
    /// start, is one line on the error stream and <see cref="ExitCode.Failed"/>.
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
                .WriteLineAsync($"bf-scraper could not start: {exception.Message}")
                .ConfigureAwait(false);
#pragma warning restore RS0030

            return (int)ExitCode.Failed;
        }
    }



    /// <summary>
    /// The HTTP client the host calls the API with.
    /// </summary>
    /// <param name="baseUrl">The API's address, ending in <c>/</c>.</param>
    internal static HttpClient Connect(Uri baseUrl)
    {
        return new HttpClient { BaseAddress = baseUrl };
    }



    /// <summary>
    /// The booking site the verb <c>run</c> does its lookups on. This is where the Playwright adapter
    /// of <c>Obe</c> is wired in; until it is, there is none, and <c>run</c> stops before it starts
    /// a run.
    /// </summary>
    // Stryker disable once Block : without the block the method returns default, which is the null it returns.
    internal static ILookupSite? OpenSite()
    {
        return null;
    }



    /// <summary>
    /// The name the claims are made under, and the trigger of a run this tool starts: the tool and
    /// the machine it runs on.
    /// </summary>
    /// <param name="machine">The name of the machine.</param>
    internal static string WorkerOn(string machine)
    {
        return $"{HostName} on {machine}";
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

        // The first Ctrl+C stops after the lookup in hand; the second ends the process (Barefoot#87).
        using var stop = new StopSignal();
        ConsoleCancelEventHandler pressed = (_, press) => press.Cancel = stop.Request();
        // Stryker disable once Assignment : the console's Ctrl+C cannot be pressed from a test; StopSignal's own tests cover what a press does.
        Console.CancelKeyPress += pressed;

        try
        {
            return await ScraperHost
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
                    Connect,
                    OpenSite(),
                    WorkerOn(Environment.MachineName),
                    stop.Token
                )
                .ConfigureAwait(false);
        }
        finally
        // Stryker disable once Block,Assignment : the console's Ctrl+C cannot be pressed from a test; the handler is only removed as the process ends.
        {
            Console.CancelKeyPress -= pressed;
        }
#pragma warning restore RS0030
    }
}
