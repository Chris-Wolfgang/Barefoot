using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Hosting.Tests.Unit;

/// <summary>
/// The retention of a command-line host's log when the log folder cannot be listed (Barefoot#919).
/// Retention is housekeeping, so the run keeps its file of the day and says once why the old files stay.
/// The log writes to the stderr of the process, so the tests replace it and run apart from every other test.
/// </summary>
#pragma warning disable RS0030 // The console sink writes to the stderr of the process and to nothing else, so these tests replace it and put it back.
[Collection("Process console")]
public sealed class HostLogRetentionTests : IDisposable
{
    private const string Host = "bf-maint";

    private const string Today = "bf-maint-20261126.log";

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}");

    private readonly string _folder;

    private readonly TextWriter _processError = Console.Error;

    private readonly StringWriter _error = new();



    public HostLogRetentionTests()
    {
        Directory.CreateDirectory(_root);
        _folder = Path.Combine(_root, "Barefoot", "logs");
        Console.SetError(_error);
    }



    /// <inheritdoc />
    public void Dispose()
    {
        Console.SetError(_processError);
        _error.Dispose();
        Directory.Delete(_root, recursive: true);
    }



    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StartListing_when_the_folder_cannot_be_listed_keeps_the_file_and_says_so_once(bool denied)
    {
        Exception failure = denied
            ? new UnauthorizedAccessException("listing denied")
            : new IOException("listing failed");

        using (var log = HostLog.StartListing(Options(), _ => throw failure))
        {
            Assert.Equal(Path.Combine(_folder, Today), log.FilePath);

            log
                .Factory
                .CreateLogger("Wolfgang.Barefoot.Sample")
                .LogInformation("still kept");
        }

        var expected = $"Cannot remove the old log files in '{_folder}': {failure.Message}";
        Assert.Equal($"[WRN] {expected}{Environment.NewLine}", _error.ToString());

        var lines = await File.ReadAllLinesAsync(Path.Combine(_folder, Today));
        Assert.Equal(2, lines.Length);
        Assert.Contains(" [WRN] ", lines[0], StringComparison.Ordinal);
        Assert.EndsWith(expected, lines[0], StringComparison.Ordinal);
        Assert.EndsWith(": still kept", lines[1], StringComparison.Ordinal);
    }



    private HostLogOptions Options()
    {
        return new HostLogOptions(Host, _folder, TestClock.AtUtc(2026, 11, 26, 9, 30));
    }
}
#pragma warning restore RS0030
