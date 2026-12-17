using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Extensions.Logging.InMemoryLogger;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// One run of <c>bf</c> in this process: its exit code, what it wrote to each stream, and what it
/// logged, in order. The log is held in memory; where a logged line ends up is the business of
/// <c>HostLog</c> and its own tests.
/// </summary>
internal sealed record AdminRun(ExitCode ExitCode, string Output, string Error, IReadOnlyList<LoggedLine> Logged)
{
    /// <summary>
    /// Runs <see cref="AdminHost"/> with <paramref name="args"/> and captures both streams and the log.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="configuration">The tool's configuration.</param>
    /// <param name="output">Where the verb's output goes; a new writer when not given.</param>
    public static async Task<AdminRun> StartAsync
    (
        string[] args,
        IConfiguration configuration,
        TextWriter? output = null
    )
    {
        using var ownOutput = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);

        using var provider = new InMemoryLoggerProvider();

        var exitCode = await AdminHost.RunAsync
        (
            args,
            output ?? ownOutput,
            error,
            provider.CreateLogger(Program.HostName),
            configuration
        );

        return new AdminRun
        (
            (ExitCode)exitCode,
            ownOutput.ToString(),
            error.ToString(),
            provider
                .LogEntries
                .Select(entry => new LoggedLine(entry.LogLevel, entry.Formatter(entry.State, entry.Exception), entry.Exception))
                .ToList()
        );
    }



    /// <summary>
    /// A configuration holding <paramref name="values"/>.
    /// </summary>
    public static IConfiguration Configuration(params (string Key, string? Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
    }
}
