using System.Globalization;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Extensions.Logging.InMemoryLogger;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// One run of <c>bf-scraper</c> in this process: its exit code, what it wrote to each stream, and what it
/// logged, in order. The log is held in memory; where a logged line ends up is the business of
/// <c>HostLog</c> and its own tests.
/// </summary>
internal sealed record ScraperRun(ExitCode ExitCode, string Output, string Error, IReadOnlyList<LoggedLine> Logged)
{
    /// <summary>The name the test runs claim under.</summary>
    public const string Worker = "bf-scraper on test";




    /// <summary>
    /// Runs <see cref="ScraperHost"/> with <paramref name="args"/> and captures both streams and the log.
    /// </summary>
    /// <param name="args">The command line.</param>
    /// <param name="configuration">The tool's configuration.</param>
    /// <param name="output">Where the verb's output goes; a new writer when not given.</param>
    /// <param name="network">Answers the calls to the API; when not given, a call fails the test.</param>
    /// <param name="site">Does the lookups of <c>run</c>; when not given, the build has no site.</param>
    /// <param name="openSite">Opens the site of <c>run</c>, in place of <paramref name="site"/>.</param>
    /// <param name="readCatalog">Reads the lists of <c>refresh-catalog</c>; when not given, the build has no site.</param>
    /// <param name="stop">The operator's stop; never cancelled when not given.</param>
    public static async Task<ScraperRun> StartAsync
    (
        string[] args,
        IConfiguration configuration,
        TextWriter? output = null,
        RecordingHttpHandler? network = null,
        ILookupSite? site = null,
        CancellationToken stop = default,
        SiteOpener? openSite = null,
        CatalogReader? readCatalog = null
    )
    {
        using var ownOutput = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);

        using var provider = new InMemoryLoggerProvider();
        using var unused = new RecordingHttpHandler(request => throw new InvalidOperationException($"No call was expected: {request.RequestUri}"));

        var exitCode = await ScraperHost.RunAsync
        (
            args,
            output ?? ownOutput,
            error,
            provider.CreateLogger(Program.HostName),
            TestClock.Create(),
            configuration,
            (network ?? unused).Client,
            openSite ?? (site is null ? null : (_, _) => Task.FromResult(site)),
            readCatalog,
            Worker,
            stop
        );

        return new ScraperRun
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
