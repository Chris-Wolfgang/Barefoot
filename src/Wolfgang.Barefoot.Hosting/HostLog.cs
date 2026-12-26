using System.Globalization;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Wolfgang.Barefoot.Hosting;

/// <summary>
/// The log of one run of a command-line host (ADR 0016, decisions 17 to 22). Warnings and errors go
/// to stderr, each with its level in front, coloured when stderr is a terminal; information and above goes to the host's file of the day. Code logs through
/// <see cref="Microsoft.Extensions.Logging.ILogger"/> only, from <see cref="Factory"/>.
/// </summary>
public sealed class HostLog : IDisposable
{
    /// <summary>How many daily files of one host are kept.</summary>
    public const int KeptFiles = 90;

    /// <summary>What one line of the file looks like. The time is in UTC.</summary>
    internal const string FileTemplate =
        "{UtcTimestamp:yyyy-MM-dd HH:mm:ss.fff}Z [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}";

    /// <summary>What one line on stderr looks like: the level and the message, with no stack trace.</summary>
    internal const string ErrorTemplate = "[{Level:u3}] {Message:lj}{NewLine}";

    /// <summary>
    /// The category EF Core logs the database commands it runs under. They are logged from Warning
    /// up only (DESIGN §14; Barefoot#142), so a migration does not write the SQL of every command.
    /// </summary>
    internal const string DatabaseCommandCategory = "Microsoft.EntityFrameworkCore.Database.Command";

    private readonly SerilogLoggerFactory _factory;



    private HostLog(SerilogLoggerFactory factory, string? filePath)
    {
        _factory = factory;
        FilePath = filePath;
    }



    /// <summary>Makes the loggers of this run.</summary>
    public ILoggerFactory Factory => _factory;



    /// <summary>
    /// The file this run logs to, or <see langword="null"/> when the run logs to stderr only.
    /// </summary>
    public string? FilePath { get; }



    /// <summary>
    /// Starts the log of one run. It makes the folder, opens the file of the day and removes the
    /// host's files beyond the newest <see cref="KeptFiles"/>. When the folder cannot be written it
    /// says so in one warning and the run logs to stderr only; it
    /// never throws for that. When the old files cannot be removed it says so in one warning and
    /// the run still logs to the file.
    /// </summary>
    /// <param name="options">The host's name, its log folder, its stderr and its clock.</param>
    public static HostLog Start(HostLogOptions options)
    {
        return StartListing(options, Directory.EnumerateFiles);
    }



    /// <summary>
    /// <see cref="Start"/>, with the way the names of the files in the log folder are listed for
    /// retention given.
    /// </summary>
    /// <param name="options">The host's name, its log folder and its clock.</param>
    /// <param name="listFolder">Lists the paths of the files in a folder.</param>
    internal static HostLog StartListing(HostLogOptions options, Func<string, IEnumerable<string>> listFolder)
    {
        ArgumentNullException.ThrowIfNull(options);

        var (filePath, problem) = PrepareFile(options);

        // The console sink writes to the stderr of the process and colours the level on a terminal.
        var configuration = new LoggerConfiguration()
            .MinimumLevel
            .Information()
            .MinimumLevel
            .Override(DatabaseCommandCategory, LogEventLevel.Warning)
            .WriteTo
            .Console
            (
                LogEventLevel.Warning,
                ErrorTemplate,
                CultureInfo.InvariantCulture,
                standardErrorFromLevel: LogEventLevel.Verbose
            );

        if (filePath is not null)
        {
            configuration = configuration
                .WriteTo
                .File
                (
                    filePath,
                    outputTemplate: FileTemplate,
                    formatProvider: CultureInfo.InvariantCulture,
                    shared: true
                );
        }

        var logger = configuration.CreateLogger();

        if (problem is not null)
        {
            logger.Warning("{Problem:l} Logging to stderr only.", problem);
        }
        else
        {
            var retentionProblem = RemoveExpired(options, listFolder);

            if (retentionProblem is not null)
            {
                logger.Warning("{Problem:l}", retentionProblem);
            }
        }

        return new HostLog
        (
            new SerilogLoggerFactory(logger, dispose: true),
            filePath
        );
    }



    /// <summary>
    /// Closes the file. The stderr of the process is left open.
    /// </summary>
    public void Dispose()
    {
        _factory.Dispose();
    }



    /// <summary>
    /// The path of the file of the day, ready to be appended to, or no path and the reason when there
    /// is no folder or it cannot be written.
    /// </summary>
    private static (string? FilePath, string? Problem) PrepareFile(HostLogOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Folder))
        {
            return (null, "There is no log folder for this user.");
        }

        try
        {
            Directory.CreateDirectory(options.Folder);

            var filePath = Path.Combine
            (
                options.Folder,
                LogFiles.NameFor(options.HostName, options.Clock.GetUtcNow())
            );

            // Serilog swallows a file it cannot open, so the file is opened here first.
            File
                .Open(filePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)
                .Dispose();

            return (filePath, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, $"Cannot write the log file in '{options.Folder}': {exception.Message}");
        }
    }



    /// <summary>
    /// Removes the host's files beyond the newest <see cref="KeptFiles"/>, or gives the reason when
    /// the folder cannot be listed. Retention is housekeeping and never a reason to log nowhere, so
    /// the file of the day is kept either way.
    /// </summary>
    private static string? RemoveExpired(HostLogOptions options, Func<string, IEnumerable<string>> listFolder)
    {
        try
        {
            var fileNames = listFolder(options.Folder)
                .Select(path => Path.GetFileName(path));

            var expired = LogFiles
                .Expired(fileNames, options.HostName, KeptFiles)
                .Select(fileName => Path.Combine(options.Folder, fileName));

            LogFiles.Remove(expired, File.Delete);

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return $"Cannot remove the old log files in '{options.Folder}': {exception.Message}";
        }
    }
}
