using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// What <c>bf-maint</c> does when the database cannot be opened and the failure is, or is not, the
/// used-up free allowance (docs/MIGRATE.md, A sleeping or exhausted database). The failure here is
/// SQLite's on a file that does not exist: its message and its error code stand in for SQL
/// Server's, and the settings name them.
/// </summary>
public sealed class FreeQuotaTests
{
    private const string ConnectionString = "Server=db.example.com;Database=barefoot";

    private const string SqliteMessage = "unable to open database file";

    private const string Unreachable =
        "The database could not be reached. bf-maint never creates a database: check that it exists, and that the firewall rule allows this machine.";

    private const string Paused =
        "Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (7:00 PM 30 November, local time).";

    private static readonly string[] Status = ["migrate", "--status"];



    [Fact]
    public async Task RunAsync_when_the_failure_matches_the_message_pattern_exits_QuotaExhausted_and_says_when_the_database_is_back()
    {
        var run = await RunAsync(Status, (FreeQuota.MessagePatternKey, SqliteMessage));

        Assert.Equal(ExitCode.QuotaExhausted, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal(Paused + Environment.NewLine, run.Error);
    }



    [Theory]
    [InlineData("migrate")]
    [InlineData("grant-roles")]
    [InlineData("verify-schema")]
    [InlineData("assign-owner", "11111111-1111-1111-1111-111111111111")]
    public async Task RunAsync_when_the_allowance_is_used_up_exits_QuotaExhausted_for_every_verb_that_opens_the_database(params string[] args)
    {
        var run = await RunAsync(args, (FreeQuota.MessagePatternKey, SqliteMessage));

        Assert.Equal(ExitCode.QuotaExhausted, run.ExitCode);
        Assert.Equal(Paused + Environment.NewLine, run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_failure_has_a_listed_error_number_exits_QuotaExhausted()
    {
        var run = await RunAsync
        (
            Status,
            (FreeQuota.ErrorNumbersKey + ":0", "42119"),
            (FreeQuota.ErrorNumbersKey + ":1", "14"),
            (FreeQuota.MessagePatternKey, "a text no failure has")
        );

        Assert.Equal(ExitCode.QuotaExhausted, run.ExitCode);
        Assert.Equal(Paused + Environment.NewLine, run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_error_numbers_are_one_value_with_commas_reads_each()
    {
        var run = await RunAsync
        (
            Status,
            (FreeQuota.ErrorNumbersKey, " 42119, 14 ,"),
            (FreeQuota.MessagePatternKey, "a text no failure has")
        );

        Assert.Equal(ExitCode.QuotaExhausted, run.ExitCode);
    }



    [Fact]
    public async Task RunAsync_when_the_failure_matches_neither_default_exits_DatabaseUnavailable_and_logs_the_raw_error()
    {
        var run = await RunAsync(Status);

        Assert.Equal(ExitCode.DatabaseUnavailable, run.ExitCode);
        Assert.Equal(Unreachable + Environment.NewLine, run.Error);
        Assert.Equal
        (
            "The database could not be opened. Error numbers: 14. SQLite Error 14: 'unable to open database file'.",
            Assert.Single(run.Logged, line => line.Level == LogLevel.Warning && line.Message.StartsWith("The database could not be opened.", StringComparison.Ordinal)).Message
        );
    }



    [Fact]
    public async Task RunAsync_when_the_settings_are_empty_uses_the_defaults()
    {
        var run = await RunAsync
        (
            Status,
            (FreeQuota.ErrorNumbersKey, " "),
            (FreeQuota.MessagePatternKey, " ")
        );

        Assert.Equal(ExitCode.DatabaseUnavailable, run.ExitCode);
    }



    [Fact]
    public async Task RunAsync_when_the_error_numbers_do_not_include_the_failures_exits_DatabaseUnavailable()
    {
        var run = await RunAsync
        (
            Status,
            (FreeQuota.ErrorNumbersKey, "13,15"),
            (FreeQuota.MessagePatternKey, "a text no failure has")
        );

        Assert.Equal(ExitCode.DatabaseUnavailable, run.ExitCode);
        Assert.Equal(Unreachable + Environment.NewLine, run.Error);
    }



    [Theory]
    [InlineData(FreeQuota.ErrorNumbersKey, "42119,many")]
    [InlineData(FreeQuota.ErrorNumbersKey + ":0", "4.5")]
    [InlineData(FreeQuota.MessagePatternKey, "(")]
    [InlineData(FreeQuota.MessagePatternKey, "(?=free)limit")]
    public async Task RunAsync_when_a_setting_is_not_valid_exits_Usage_and_opens_nothing(string key, string value)
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        var run = await HostRun.StartAsync(Status, Configuration((key, value)), schema.Open);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal(FreeQuota.NotValid + Environment.NewLine, run.Error);
        Assert.Empty(schema.ConnectionStrings);
    }



    [Fact]
    public async Task RunAsync_when_the_options_have_no_recorder_exits_DatabaseUnavailable_and_logs_no_raw_error()
    {
        var run = await HostRun.StartAsync
        (
            Status,
            Configuration((FreeQuota.MessagePatternKey, SqliteMessage)),
            _ => OnMissingFile()
        );

        Assert.Equal(ExitCode.DatabaseUnavailable, run.ExitCode);
        Assert.DoesNotContain(run.Logged, line => line.Message.StartsWith("The database could not be opened.", StringComparison.Ordinal));
    }



    [Theory]
    [InlineData("2026-11-28T10:15:00+00:00", -5, "1 December 2026 00:00 UTC (7:00 PM 30 November, local time)")]
    [InlineData("2026-12-31T23:59:00+00:00", 1, "1 January 2027 00:00 UTC (1:00 AM 1 January, local time)")]
    [InlineData("2026-02-10T08:00:00+00:00", 0, "1 March 2026 00:00 UTC (12:00 AM 1 March, local time)")]
    public void Sentence_when_given_a_clock_names_the_first_of_the_next_month_in_UTC_and_in_local_time(string now, int localOffsetHours, string expected)
    {
        var clock = ClockAt(now, localOffsetHours);

        Assert.Equal
        (
            $"Monthly free database allowance used up. The database is paused until {expected}.",
            FreeQuota.Sentence(clock)
        );
    }



    [Fact]
    public void NumbersIn_when_the_failure_and_an_exception_inside_it_carry_numbers_lists_them_in_order()
    {
        var failure = new InvalidOperationException("outer", new TimeoutException("middle", new InvalidOperationException("inner")));

        Assert.Equal
        (
            "5, 1, 2, 5",
            FreeQuota.NumbersIn(failure, exception => exception is TimeoutException ? [1, 2] : [5])
        );
    }



    [Fact]
    public void NumbersIn_when_nothing_carries_a_number_says_none()
    {
        Assert.Equal("none", FreeQuota.NumbersIn(new InvalidOperationException("outer"), _ => []));
    }



    private static Task<HostRun> RunAsync(string[] args, params (string Key, string Value)[] settings)
    {
        return HostRun.StartAsync
        (
            args,
            Configuration(settings),
            _ => OnMissingFile(new ConnectionFailureRecorder()),
            clock: ClockAt("2026-11-28T10:15:00+00:00", -5),
            errorNumbersOf: SqliteCodes
        );
    }



    private static IConfiguration Configuration(params (string Key, string Value)[] settings)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection
            (
                settings
                    .Select(setting => new KeyValuePair<string, string?>(setting.Key, setting.Value))
                    .Append(new KeyValuePair<string, string?>("ConnectionStrings:Barefoot", ConnectionString))
            )
            .Build();
    }



    private static IEnumerable<int> SqliteCodes(Exception exception)
    {
        return exception is SqliteException sqlite ? [sqlite.SqliteErrorCode] : [];
    }



    private static Microsoft.Extensions.Time.Testing.FakeTimeProvider ClockAt(string now, int localOffsetHours)
    {
        var clock = TestClock.At(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture));
        clock.SetLocalTimeZone
        (
            TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(localOffsetHours), "test", "test")
        );

        return clock;
    }



    /// <summary>
    /// A context on a file that does not exist, opened in a mode that does not create it. EF's check
    /// tries to open it, so a recorder in the options sees the failure.
    /// </summary>
    private static BarefootDbContext OnMissingFile(ConnectionFailureRecorder? recorder = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}.db");
        var builder = new DbContextOptionsBuilder<BarefootDbContext>().UseSqlite($"Data Source={path};Mode=ReadWrite;Pooling=False");

        if (recorder is not null)
        {
            builder.AddInterceptors(recorder);
        }

        return new BarefootDbContext(builder.Options);
    }
}
