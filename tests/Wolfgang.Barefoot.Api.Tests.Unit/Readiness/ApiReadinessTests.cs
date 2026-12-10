using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Data.Readiness;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ApiReadinessTests
{
    [Fact]
    public async Task AddReadiness_when_the_host_is_built_gives_one_readiness_that_has_not_probed()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var readiness = app.Services.GetRequiredService<DatabaseReadiness>();

        Assert.Same(readiness, app.Services.GetRequiredService<DatabaseReadiness>());
        Assert.Equal(ReadinessState.Unknown, readiness.State);
        Assert.Equal(0, readiness.Attempts);
    }



    [Fact]
    public void AddReadiness_when_given_no_services_throws()
    {
        Assert.Throws<ArgumentNullException>("services", () => ApiReadiness.AddReadiness(null!));
    }



    [Fact]
    public async Task WaitUntilReadyAsync_when_SQL_Server_cannot_be_reached_is_Unavailable_with_its_error_numbers()
    {
        await using var app = ApiHost.Create(Unreachable);
        var readiness = app.Services.GetRequiredService<DatabaseReadiness>();
        var log = new RecordingLogger();

        var state = await readiness.WaitUntilReadyAsync(CancellationToken.None);
        ApiReadiness.Log(log, readiness, state);

        var failure = SqlServerFailureIn(readiness.LastError!);
        var numbers = failure.Errors.Cast<SqlError>().Select(error => error.Number).ToList();
        Assert.Equal(ReadinessState.Unavailable, state);
        Assert.NotEmpty(numbers);
        Assert.Equal(numbers, ApiReadiness.ErrorNumbersOf(failure));
        Assert.Equal(numbers, ApiReadiness.ErrorNumbersIn(readiness.LastError!));
        Assert.Contains($"SQL error numbers [{string.Join(", ", numbers)}]", Assert.Single(log.Entries).Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Watch_when_the_state_changes_logs_each_change()
    {
        var log = new RecordingLogger();
        var readiness = Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create());

        ApiReadiness.Watch(readiness, log);
        await readiness.WaitUntilReadyAsync(CancellationToken.None);

        Assert.Equal
        (
            ["Database readiness is Waking after 1 attempt(s) and 00:00:00", "Database readiness is Ready after 1 attempt(s) and 00:00:00"],
            log.Entries.Select(entry => entry.Message)
        );
    }



    [Fact]
    public void ErrorNumbersOf_when_the_failure_is_not_SQL_Server_s_gives_none()
    {
        Assert.Empty(ApiReadiness.ErrorNumbersOf(new InvalidOperationException("down")));
    }



    [Fact]
    public async Task Log_when_the_database_cannot_be_reached_warns_with_the_error()
    {
        var log = new RecordingLogger();
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("server not found")));

        ApiReadiness.Log(log, readiness, readiness.State);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Database readiness is Unavailable after 1 attempt(s) and 00:00:00; SQL error numbers []: server not found", entry.Message);
    }



    [Fact]
    public async Task Log_when_the_allowance_is_used_up_warns_with_the_error()
    {
        var log = new RecordingLogger();
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("free limit")));

        ApiReadiness.Log(log, readiness, readiness.State);

        Assert.Equal(LogLevel.Warning, Assert.Single(log.Entries).Level);
    }



    [Theory]
    [InlineData(ReadinessState.Waking)]
    [InlineData(ReadinessState.Unavailable)]
    public async Task Log_when_no_failure_explains_the_state_informs(ReadinessState state)
    {
        var log = new RecordingLogger();
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Behind));

        ApiReadiness.Log(log, readiness, state);

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Equal($"Database readiness is {state} after 1 attempt(s) and 00:00:00", entry.Message);
    }



    /// <summary>The SQL Server failure in <paramref name="failure"/> or inside it: EF wraps one it treated as transient.</summary>
    private static SqlException SqlServerFailureIn(Exception failure)
    {
        return failure as SqlException ?? SqlServerFailureIn(Assert.IsType<Exception>(failure.InnerException, exactMatch: false));
    }



    /// <summary>A host whose database name cannot resolve (the reserved <c>.invalid</c> domain), tried once, for a second.</summary>
    private static string[] Unreachable =>
    [
        "--environment=Production",
        "--ConnectionStrings:Barefoot=Server=tcp:barefoot.invalid,1433",
        "--Database:ConnectTimeoutSeconds=1",
        "--Database:MaxRetryCount=0",
    ];
}
