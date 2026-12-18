using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// The configuration check <c>bf-maint</c> makes before it runs any verb (docs/SETTINGS.md, "Unknown keys
/// warn at start-up"; issue #137): a key of the <c>Database</c> section it does not read is a warning, and
/// a free-allowance setting that is not valid stops every verb with <see cref="ExitCode.Usage"/>.
/// </summary>
public sealed class MaintenanceConfigurationTests
{
    private const string Warning =
        "Configuration key {0} is not known to bf-maint, so it is ignored. Check its spelling and its section.";



    [Fact]
    public void UnknownKeys_when_the_section_holds_known_and_unknown_keys_reports_the_unknown_by_full_path_in_order()
    {
        var configuration = Configuration
        (
            ("Database:FreeQuotaMessagePattern", "free"),
            ("Database:ConnectTimeoutSeconds", "120"),
            ("Database:FreeQuotaErrorNumbers:0", "42119"),
            ("Database:FreeQuotaMesagePattern", "typo")
        );

        Assert.Equal
        (
            ["Database:ConnectTimeoutSeconds", "Database:FreeQuotaMesagePattern"],
            MaintenanceConfiguration.UnknownKeys(configuration)
        );
    }



    [Fact]
    public void UnknownKeys_when_a_known_key_is_in_another_case_does_not_report_it()
    {
        var configuration = Configuration
        (
            ("database:freequotaerrornumbers", "42119"),
            ("DATABASE:FREEQUOTAMESSAGEPATTERN", "free")
        );

        Assert.Empty(MaintenanceConfiguration.UnknownKeys(configuration));
    }



    [Fact]
    public void UnknownKeys_when_a_key_is_outside_the_section_does_not_report_it()
    {
        var configuration = Configuration
        (
            ("ConnectionStrings:Barefoot", "Server=db.example.com"),
            ("Logging:LogLevel:Default", "Information")
        );

        Assert.Empty(MaintenanceConfiguration.UnknownKeys(configuration));
    }



    [Fact]
    public async Task RunAsync_when_a_key_is_unknown_logs_a_warning_naming_it_and_runs_the_verb()
    {
        var run = await HostRun.StartAsync
        (
            ["--help"],
            Configuration(("Database:MaxRetryCount", "3")),
            NeverOpened
        );

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            new LoggedLine(LogLevel.Warning, string.Format(System.Globalization.CultureInfo.InvariantCulture, Warning, "Database:MaxRetryCount"), null),
            run.Logged[1]
        );
    }



    [Fact]
    public async Task RunAsync_when_every_key_is_known_logs_no_warning()
    {
        var run = await HostRun.StartAsync
        (
            ["--help"],
            Configuration(("Database:FreeQuotaErrorNumbers", "42119")),
            NeverOpened
        );

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.DoesNotContain(run.Logged, line => line.Level == LogLevel.Warning);
    }



    [Theory]
    [InlineData("--help")]
    [InlineData("migrate", "--script", "--output", "never-written.sql")]
    public async Task RunAsync_when_a_setting_is_not_valid_exits_Usage_for_a_verb_that_opens_no_database(params string[] args)
    {
        var run = await HostRun.StartAsync
        (
            args,
            Configuration((FreeQuota.ErrorNumbersKey, "many")),
            NeverOpened
        );

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal(FreeQuota.NotValid + Environment.NewLine, run.Error);
        Assert.False(File.Exists("never-written.sql"));
    }



    [Fact]
    public async Task RunAsync_when_a_setting_is_not_valid_logs_the_sentence_and_the_exit_code()
    {
        var run = await HostRun.StartAsync
        (
            ["--help"],
            Configuration((FreeQuota.MessagePatternKey, "(")),
            NeverOpened
        );

        Assert.Equal
        (
            [
                new LoggedLine(LogLevel.Information, "bf-maint --help", null),
                new LoggedLine(LogLevel.Information, "stderr: " + FreeQuota.NotValid, null),
                new LoggedLine(LogLevel.Information, "exit code 4 (Usage)", null),
            ],
            run.Logged
        );
    }



    private static IConfiguration Configuration(params (string Key, string Value)[] settings)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value)))
            .Build();
    }



    [Fact]
    public void NeverOpened_when_a_run_opens_the_database_fails_naming_the_connection_string()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => NeverOpened("Server=nowhere"));

        Assert.Equal("The run opened Server=nowhere, which it must not do.", thrown.Message);
    }



    private static BarefootDbContext NeverOpened(string connectionString)
    {
        throw new InvalidOperationException($"The run opened {connectionString}, which it must not do.");
    }
}
