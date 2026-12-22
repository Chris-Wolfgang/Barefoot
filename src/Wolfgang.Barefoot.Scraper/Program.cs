using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Hosting;
using Wolfgang.Barefoot.Obe;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Catalog;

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
    /// How Chromium is started: headless unless <paramref name="headed"/>.
    /// </summary>
    /// <param name="headed">Whether Chromium shows its window.</param>
    internal static BrowserOptions BrowserFor(bool headed)
    {
        return new BrowserOptions(Headless: !headed);
    }



    /// <summary>
    /// Opens the booking site in Chromium through <c>Obe</c>'s <see cref="BookingSite"/>, kept in
    /// <paramref name="opened"/> so that the browser is closed when the verb is done.
    /// </summary>
    /// <param name="opened">Where what is opened is kept until the process closes it.</param>
    internal static SiteOpener OpenSite(OpenedSites opened)
    {
        return async (headed, cancellationToken) => await opened
            .OpenAsync(token => BookingSite.OpenAsync(BrowserFor(headed), token), cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Opens the booking site in Chromium, as <see cref="OpenSite"/> does, and reads the airport and
    /// resort lists on its page.
    /// </summary>
    /// <param name="opened">Where what is opened is kept until the process closes it.</param>
    internal static CatalogReader ReadCatalog(OpenedSites opened)
    {
        return async (headed, cancellationToken) =>
        {
            var site = await opened
                .OpenAsync(token => BookingSite.OpenAsync(BrowserFor(headed), token), cancellationToken)
                .ConfigureAwait(false);

            return await site
                .ReadCatalogAsync(cancellationToken)
                .ConfigureAwait(false);
        };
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

        // The browser a verb opened closes before the log does, whatever the verb did.
        var opened = new OpenedSites();
        await using var closing = opened.ConfigureAwait(false);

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
                    OpenSite(opened),
                    ReadCatalog(opened),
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
