using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

public sealed class MaintenanceHostTests
{
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection([new KeyValuePair<string, string?>("ConnectionStrings:Barefoot", "Server=db.example.com")])
        .Build();



    [Fact]
    public async Task RunAsync_when_asked_for_help_writes_the_verbs_to_output_and_exits_Ok()
    {
        var run = await HostRun.StartAsync(["--help"], Configuration, NeverOpened);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("Changes and reports the schema of Barefoot's database.", run.Output, StringComparison.Ordinal);
        Assert.Contains("migrate", run.Output, StringComparison.Ordinal);
        Assert.Contains("Moves the schema to a migration: by default up to the latest this build ships.", run.Output, StringComparison.Ordinal);
        Assert.Contains("grant-roles", run.Output, StringComparison.Ordinal);
        Assert.Contains("assign-owner", run.Output, StringComparison.Ordinal);
        Assert.Contains("verify-schema", run.Output, StringComparison.Ordinal);
        Assert.Contains("Moves everything the \"Unassigned\" user owns to the user named. Run it once.", run.Output, StringComparison.Ordinal);
        Assert.Contains("Makes the API's database user and adds it to its roles. Running it again changes nothing.", run.Output, StringComparison.Ordinal);
        Assert.Empty(run.Error);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_on_migrate_describes_status()
    {
        var run = await HostRun.StartAsync(["migrate", "--help"], Configuration, NeverOpened);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("--status", run.Output, StringComparison.Ordinal);
        Assert.Contains("Changes nothing.", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_given_no_verb_exits_Usage()
    {
        var run = await HostRun.StartAsync([], Configuration, NeverOpened);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.NotEmpty(run.Error);
    }



    [Theory]
    [InlineData("migrat")]
    [InlineData("migrate", "--statu")]
    [InlineData("migrate", "--status", "extra")]
    public async Task RunAsync_when_the_arguments_do_not_parse_names_each_problem_and_exits_Usage(params string[] args)
    {
        var run = await HostRun.StartAsync(args, Configuration, NeverOpened);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Contains(args[^1], run.Error, StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_a_verb_throws_logs_one_error_and_exits_Failed()
    {
        var run = await HostRun.StartAsync(["migrate", "--status"], Configuration, NeverOpened);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Empty(run.Error);
        Assert.Equal
        (
            "bf-maint failed: No test here opens a database, and one asked for Server=db.example.com.",
            run.LoggedError
        );
    }



    [Fact]
    public async Task RunAsync_when_the_log_cannot_start_exits_Failed_and_does_not_throw()
    {
        var exitCode = await Program.RunAsync(["--help"], "not\0a folder");

        Assert.Equal((int)ExitCode.Failed, exitCode);
    }



    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 4)]
    [InlineData(8, 8)]
    [InlineData(130, 1)]
    [InlineData(-1, 1)]
    [InlineData(999, 1)]
    public void Known_when_given_an_exit_code_keeps_one_of_the_table_and_gives_Failed_for_any_other(int given, int expected)
    {
        Assert.Equal(expected, MaintenanceHost.Known(given));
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
                new Regex(@"\Abf-maint-\d{8}\.log\z", RegexOptions.None, TimeSpan.FromSeconds(1)),
                Path.GetFileName(file)
            );
            Assert.EndsWith
            (
                $"Z [INF] bf-maint: exit code 0 (Ok){Environment.NewLine}",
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



    [Fact]
    public async Task RunAsync_when_run_from_Program_for_a_script_starts_it_with_the_preamble_for_SQL_Server()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}");
        var script = Path.Combine(folder, "upgrade.sql");
        try
        {
            var exitCode = await Program.RunAsync(["migrate", "--script", "--output", script], folder);

            Assert.Equal((int)ExitCode.Ok, exitCode);
            Assert.StartsWith
            (
                $"{SqlServerDatabase.ScriptPreamble}IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL",
                await File.ReadAllTextAsync(script),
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



    [Fact]
    public async Task RunAsync_when_a_run_succeeds_logs_the_command_line_and_the_exit_code()
    {
        var run = await HostRun.StartAsync(["--help"], Configuration, NeverOpened);

        Assert.Equal
        (
            [
                new LoggedLine(LogLevel.Information, "bf-maint --help", null),
                new LoggedLine(LogLevel.Information, "exit code 0 (Ok)", null),
            ],
            run.Logged
        );
    }



    [Fact]
    public async Task RunAsync_when_the_arguments_do_not_parse_logs_what_stderr_was_told()
    {
        var run = await HostRun.StartAsync(["migrate", "--status", "extra"], Configuration, NeverOpened);

        var told = run
            .Error
            .Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.NotEmpty(told);
        Assert.Equal
        (
            [
                new LoggedLine(LogLevel.Information, "bf-maint migrate --status extra", null),
                .. told.Select(line => new LoggedLine(LogLevel.Information, $"stderr: {line}", null)),
                new LoggedLine(LogLevel.Information, "exit code 4 (Usage)", null),
            ],
            run.Logged
        );
    }



    [Fact]
    public async Task RunAsync_when_a_verb_throws_logs_the_exception_and_then_the_exit_code()
    {
        var run = await HostRun.StartAsync(["migrate", "--status"], Configuration, NeverOpened);

        Assert.Equal(3, run.Logged.Count);
        Assert.Equal(LogLevel.Error, run.Logged[1].Level);
        var exception = Assert.IsType<InvalidOperationException>(run.Logged[1].Exception);
        Assert.Equal("No test here opens a database, and one asked for Server=db.example.com.", exception.Message);
        Assert.NotNull(exception.StackTrace);
        Assert.Equal(new LoggedLine(LogLevel.Information, "exit code 1 (Failed)", null), run.Logged[2]);
    }



    private static BarefootDbContext NeverOpened(string connectionString)
    {
        throw new InvalidOperationException($"No test here opens a database, and one asked for {connectionString}.");
    }
}
