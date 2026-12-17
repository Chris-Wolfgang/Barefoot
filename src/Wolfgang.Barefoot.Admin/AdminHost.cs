using System.CommandLine;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Hosting;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// Runs one <c>bf</c> command line and returns its exit code (ADR 0007). It writes a verb's own output
/// to <c>output</c> and everything else to <c>error</c>, so a test can capture both. The log gets the
/// command line, every line written to <c>error</c>, and the exit code.
/// </summary>
internal static class AdminHost
{
    /// <summary>What <c>bf</c> says when the API's address in the configuration is not one.</summary>
    internal static readonly string BaseUrlNotValid =
        $"{AdminConfiguration.BaseUrlKey} is not an absolute http or https address with no query. Set it to the API's address, such as https://api.example.com/.";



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
    /// <param name="cancellationToken">Cancels the verb.</param>
    public static async Task<int> RunAsync
    (
        IReadOnlyList<string> args,
        TextWriter output,
        TextWriter error,
        ILogger log,
        TimeProvider clock,
        IConfiguration configuration,
        Func<Uri, HttpClient> connect,
        CancellationToken cancellationToken = default
    )
    {
        log.LogInformation("bf {Arguments}", string.Join(' ', args));

        using var errors = new LoggedWriter(error, log);

        // The configuration is checked before any verb runs, so an address that is not valid stops
        // every verb, even one that never calls the API (issue #137).
        AdminConfiguration.WarnUnknownKeys(configuration, log);

        if (!AdminConfiguration.TryReadBaseUrl(configuration, out var baseUrl))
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
                },
                log,
                Root(api),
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
    /// Every verb of <c>bf</c>, each given the way to the API.
    /// </summary>
    /// <param name="api">How a verb reaches the API.</param>
    private static RootCommand Root(ApiConnection api)
    {
        return new RootCommand("Barefoot's command-line client: the steps that ask the API to do something.")
        {
            VersionCommand.Create(),
            SendDigestsCommand.Create(api),
            DigestsCommand.Create(api),
            SearchCommand.Create(api),
            SettingsCommand.Create(api),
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
            log.LogError(exception, "bf failed: {Reason}", exception.Message);

            return (int)ExitCode.Failed;
        }
    }
}
