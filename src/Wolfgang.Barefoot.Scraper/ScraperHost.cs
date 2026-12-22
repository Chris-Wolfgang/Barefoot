using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Hosting;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// Runs one <c>bf-scraper</c> command line and returns its exit code (ADR 0007). It writes a verb's own output
/// to <c>output</c> and everything else to <c>error</c>, so a test can capture both. The log gets the
/// command line, every line written to <c>error</c>, and the exit code.
/// </summary>
internal static class ScraperHost
{
    /// <summary>What <c>bf-scraper</c> says when the API's address in the configuration is not one.</summary>
    internal static readonly string BaseUrlNotValid =
        $"{ScraperConfiguration.BaseUrlKey} is not an absolute http or https address with no query. Set it to the API's address, such as https://api.example.com/.";



    /// <summary>
    /// Parses <paramref name="args"/>, runs the verb they name and returns its <see cref="ExitCode"/>
    /// as a number. An API address that is set but is not valid, and arguments that do not parse,
    /// exit <see cref="ExitCode.Usage"/>; a key of the <c>Api</c> section the tool does not read is
    /// logged as a warning. An exception no verb handled is logged as an error, which is one line on
    /// stderr and the stack trace in the file, and exits <see cref="ExitCode.Failed"/>.
    /// </summary>
    /// <param name="args">The command line, without the name of the executable.</param>
    /// <param name="output">Where a verb writes its own output.</param>
    /// <param name="error">Where everything else is written.</param>
    /// <param name="log">The log of this run. Its warnings and errors reach the same stderr as <paramref name="error"/>.</param>
    /// <param name="clock">Times the waits before a failed call to the API is sent again.</param>
    /// <param name="configuration">Holds the <c>Api</c> section.</param>
    /// <param name="connect">Makes the HTTP client whose base address is the API's address.</param>
    /// <param name="openSite">Opens the site the lookups of <c>run</c> are done on, or <see langword="null"/> when this build has no way to the site.</param>
    /// <param name="readCatalog">Reads the airport and resort lists of <c>refresh-catalog</c>, or <see langword="null"/> when this build has no way to the site.</param>
    /// <param name="worker">The name the claims of <c>run</c> are made under.</param>
    /// <param name="cancellationToken">
    /// The operator's stop: <c>run</c> ends after the lookup in hand and still reports it (Barefoot#87).
    /// </param>
    public static async Task<int> RunAsync
    (
        IReadOnlyList<string> args,
        TextWriter output,
        TextWriter error,
        ILogger log,
        TimeProvider clock,
        IConfiguration configuration,
        Func<Uri, HttpClient> connect,
        SiteOpener? openSite,
        CatalogReader? readCatalog,
        string worker,
        CancellationToken cancellationToken = default
    )
    {
        log.LogInformation("bf-scraper {Arguments}", string.Join(' ', args));

        using var errors = new LoggedWriter(error, log);

        // The configuration is checked before any verb runs, so an address that is not valid stops
        // every verb, even one that never calls the API (issue #137).
        ScraperConfiguration.WarnUnknownKeys(configuration, log);

        if (!ScraperConfiguration.TryReadBaseUrl(configuration, out var baseUrl))
        {
            await errors
                .WriteLineAsync(BaseUrlNotValid)
                .ConfigureAwait(false);

            return Exit(log, (int)ExitCode.Usage);
        }

        var api = new ApiConnection(baseUrl, connect, clock);

        var exitCode = await RunVerbAsync
            (
                args,
                new InvocationConfiguration
                {
                    Output = output,
                    Error = errors,
                    EnableDefaultExceptionHandler = false,

                    // The host's own stop owns Ctrl+C: the library's would cancel the lookup and
                    // then end the process before the result is reported.
                    ProcessTerminationTimeout = null,
                },
                log,
                Root(api, openSite, readCatalog, worker, clock, log),
                cancellationToken
            )
            .ConfigureAwait(false);

        return Exit(log, exitCode);
    }



    /// <summary>
    /// An exit code of the table (<see cref="ExitCode"/>). The command-line library can answer with
    /// a code of its own, for example when a cancelled command does not end in the time it allows;
    /// a caller that reads exit codes is given <see cref="ExitCode.Failed"/> for any such code.
    /// </summary>
    /// <param name="exitCode">What the command line answered.</param>
    internal static int Known(int exitCode)
    {
        return Enum.IsDefined((ExitCode)exitCode)
            ? exitCode
            : (int)ExitCode.Failed;
    }



    /// <summary>
    /// Every verb of <c>bf-scraper</c>.
    /// </summary>
    private static RootCommand Root(ApiConnection api, SiteOpener? openSite, CatalogReader? readCatalog, string worker, TimeProvider clock, ILogger log)
    {
        return new RootCommand("Barefoot's worker: reads the booking site's catalog and does the lookups of a run, and reports both to the API.")
        {
            VersionCommand.Create(),
            RunCommand.Create(api, openSite, worker, clock, log),
            RefreshCatalogCommand.Create(api, readCatalog, log),
        };
    }



    private static int Exit(ILogger log, int exitCode)
    {
        log.LogInformation("exit code {Code} ({Name})", exitCode, ((ExitCode)exitCode).ToString());

        return exitCode;
    }



    private static async Task<int> RunVerbAsync
    (
        IReadOnlyList<string> args,
        InvocationConfiguration invocation,
        ILogger log,
        RootCommand root,
        CancellationToken cancellationToken
    )
    {
        var parsed = root.Parse(args);
        if (parsed.Errors.Count > 0)
        {
            foreach (var parseError in parsed.Errors)
            {
                await invocation
                    .Error
                    .WriteLineAsync(parseError.Message)
                    .ConfigureAwait(false);
            }

            return (int)ExitCode.Usage;
        }

        try
        {
            var exitCode = await parsed
                .InvokeAsync(invocation, cancellationToken)
                .ConfigureAwait(false);

            return Known(exitCode);
        }
#pragma warning disable CA1031 // The host is the last place an exception can be turned into an exit code (ADR 0007, Consequences).
        catch (Exception exception)
#pragma warning restore CA1031
        {
            log.LogError(exception, "bf-scraper failed: {Reason}", exception.Message);

            return (int)ExitCode.Failed;
        }
    }
}
