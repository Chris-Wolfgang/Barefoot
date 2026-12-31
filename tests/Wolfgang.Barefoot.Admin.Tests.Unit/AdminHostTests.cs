using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <see cref="AdminHost"/> and <see cref="Program"/>: the command line, the configuration check made
/// before any verb, the log of a run, and the exit codes of ADR 0007.
/// </summary>
public sealed class AdminHostTests
{
    private static readonly Microsoft.Extensions.Configuration.IConfiguration Configured =
        AdminRun.Configuration(("Api:BaseUrl", "https://api.example.com/"));



    [Fact]
    public async Task RunAsync_when_asked_for_the_version_writes_it_and_exits_Ok_without_an_address()
    {
        var run = await AdminRun.StartAsync(["version"], AdminRun.Configuration());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(VersionCommand.Text(typeof(AdminHost).Assembly) + Environment.NewLine, run.Output);
        Assert.Empty(run.Error);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_says_what_the_tool_and_each_verb_do()
    {
        var run = await AdminRun.StartAsync(["--help"], AdminRun.Configuration());

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("Barefoot's command-line client", run.Output, StringComparison.Ordinal);
        Assert.Contains("Shows the build of this tool", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_a_run_succeeds_logs_the_command_line_and_the_exit_code()
    {
        var run = await AdminRun.StartAsync(["version"], Configured);

        Assert.Equal
        (
            [
                new LoggedLine(LogLevel.Information, "bf version", null),
                new LoggedLine(LogLevel.Information, "exit code 0 (Ok)", null),
            ],
            run.Logged
        );
    }



    [Fact]
    public async Task RunAsync_when_the_verb_is_not_known_writes_why_and_exits_Usage()
    {
        var run = await AdminRun.StartAsync(["sned-digests"], Configured);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Contains("sned-digests", run.Error, StringComparison.Ordinal);
        Assert.Empty(run.Output);
    }



    [Theory]
    [InlineData("api.example.com")]
    [InlineData("ftp://api.example.com/")]
    public async Task RunAsync_when_the_address_is_not_valid_exits_Usage_before_any_verb(string address)
    {
        var run = await AdminRun.StartAsync(["version"], AdminRun.Configuration(("Api:BaseUrl", address)));

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal(AdminHost.BaseUrlNotValid + Environment.NewLine, run.Error);
        Assert.StartsWith("Api:BaseUrl is not an absolute http or https address", run.Error, StringComparison.Ordinal);
        Assert.Empty(run.Output);
        Assert.Equal(new LoggedLine(LogLevel.Information, "exit code 4 (Usage)", null), run.Logged[^1]);
    }



    [Fact]
    public async Task RunAsync_when_a_key_is_unknown_logs_a_warning_naming_it_and_runs_the_verb()
    {
        var run = await AdminRun.StartAsync
        (
            ["version"],
            AdminRun.Configuration(("Api:BaseUrl", "https://api.example.com/"), ("Api:BaseUri", "typo"))
        );

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            new LoggedLine(LogLevel.Warning, "Configuration key Api:BaseUri is not known to bf, so it is ignored. Check its spelling and its section.", null),
            run.Logged[1]
        );
    }



    [Fact]
    public async Task RunAsync_when_a_verb_throws_logs_the_error_and_exits_Failed()
    {
        var output = new StringWriter(CultureInfo.InvariantCulture);
        await output.DisposeAsync();

        var run = await AdminRun.StartAsync(["version"], Configured, output);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        var logged = Assert.Single(run.Logged, line => line.Level == LogLevel.Error);
        Assert.IsType<ObjectDisposedException>(logged.Exception);
        Assert.StartsWith("bf failed: ", logged.Message, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(11, 11)]
    [InlineData(130, 1)]
    [InlineData(-1, 1)]
    public void Known_when_given_an_exit_code_keeps_one_of_the_table_and_gives_Failed_for_any_other(int given, int expected)
    {
        Assert.Equal(expected, AdminHost.Known(given));
    }



    [Fact]
    public async Task RunAsync_when_the_log_cannot_start_exits_Failed_and_does_not_throw()
    {
        // A path no file system takes: the log throws before the host can answer.
        var exitCode = await Program.RunAsync(["--help"], "bad\0folder");

        Assert.Equal((int)ExitCode.Failed, exitCode);
    }



    [Fact]
    public async Task RunAsync_when_run_from_Program_exits_Ok_and_writes_the_log_file_of_the_day()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}");
        try
        {
            var exitCode = await Program.RunAsync(["--help"], folder);

            Assert.Equal((int)ExitCode.Ok, exitCode);
            var file = Assert.Single(Directory.EnumerateFiles(folder));
            Assert.Matches
            (
                new Regex(@"\Abf-\d{8}\.log\z", RegexOptions.None, TimeSpan.FromSeconds(1)),
                Path.GetFileName(file)
            );
            Assert.EndsWith
            (
                $"Z [INF] bf: exit code 0 (Ok){Environment.NewLine}",
                await File.ReadAllTextAsync(file),
                StringComparison.Ordinal
            );
        }
        finally
        {
            // The folder is missing when RunAsync never created it; deleting it then would
            // throw and hide the assertion that failed.
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}
