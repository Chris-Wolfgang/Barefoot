using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Data;

namespace Wolfgang.Barefoot.Maintenance.Tests.Unit;

/// <summary>
/// <c>bf-maint migrate --status</c>, run in-process with captured streams: one test per exit code
/// (docs/MIGRATE.md).
/// </summary>
public sealed class MigrateStatusTests
{
    private const string ConnectionString = "Server=db.example.com;Database=barefoot";

    private const string Later = "99990101000000_Later";

    private static readonly string[] Status = ["migrate", "--status"];



    [Fact]
    public async Task RunAsync_when_the_database_is_at_the_expected_version_reports_it_and_exits_Ok()
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        var run = await RunAsync(Status, schema.Open);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            $"current: {TestSchema.Latest}\nexpected: {TestSchema.Latest}\nstate: UpToDate\npending: none\nunknown: none{Environment.NewLine}",
            run.Output
        );
        Assert.Empty(run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_database_is_behind_names_the_pending_migration_and_exits_MissingMigration()
    {
        await using var schema = await TestSchema.CreateAsync();

        var run = await RunAsync(Status, schema.Open);

        Assert.Equal(ExitCode.MissingMigration, run.ExitCode);
        Assert.Equal
        (
            $"current: none\nexpected: {TestSchema.Latest}\nstate: MissingMigration\npending: {TestSchema.ShippedListed}\nunknown: none{Environment.NewLine}",
            run.Output
        );
        Assert.Equal($"Missing migration: {TestSchema.ShippedListed}. Run `bf-maint migrate`.{Environment.NewLine}", run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_database_is_newer_than_the_build_exits_Refused()
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll, Later, "99990201000000_Latest"]);

        var run = await RunAsync(Status, schema.Open);

        Assert.Equal(ExitCode.Refused, run.ExitCode);
        Assert.Equal
        (
            $"current: 99990201000000_Latest\nexpected: {TestSchema.Latest}\nstate: NewerSchema\npending: none\nunknown: {Later}, 99990201000000_Latest{Environment.NewLine}",
            run.Output
        );
        Assert.Equal($"The database is newer than this build. Deploy the matching build.{Environment.NewLine}", run.Error);
    }



    [Fact]
    public async Task RunAsync_when_given_a_connection_string_opens_the_database_it_names()
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        await RunAsync(Status, schema.Open);

        Assert.Equal([ConnectionString], schema.ConnectionStrings);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RunAsync_when_no_connection_string_is_configured_exits_Usage_and_opens_nothing(string? connectionString)
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);

        var run = await RunAsync(Status, schema.Open, connectionString);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal
        (
            $"No connection string. Set the environment variable ConnectionStrings__Barefoot, or the user secret ConnectionStrings:Barefoot.{Environment.NewLine}",
            run.Error
        );
        Assert.Empty(schema.ConnectionStrings);
    }



    [Theory]
    [InlineData("migrate", "--status")]
    [InlineData("migrate")]
    [InlineData("grant-roles")]
    [InlineData("verify-schema")]
    [InlineData("assign-owner", "11111111-1111-1111-1111-111111111111")]
    public async Task RunAsync_when_the_connection_string_is_not_valid_exits_Usage_without_quoting_it(params string[] args)
    {
        var run = await RunAsync(args, NotAConnectionString);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal($"The connection string ConnectionStrings:Barefoot is not a valid connection string.{Environment.NewLine}", run.Error);
        Assert.DoesNotContain(run.Logged, line => $"{line.Message}{line.Exception}".Contains(ConnectionString, StringComparison.Ordinal));
    }



    [Fact]
    public async Task RunAsync_when_the_database_does_not_exist_exits_DatabaseUnavailable_and_creates_nothing()
    {
        var path = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}.db");

        var run = await RunAsync(Status, _ => OnFile(path));

        Assert.Equal(ExitCode.DatabaseUnavailable, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.Equal
        (
            $"The database could not be reached. bf-maint never creates a database: check that it exists, and that the firewall rule allows this machine.{Environment.NewLine}",
            run.Error
        );
        Assert.False(File.Exists(path));
    }



    [Fact]
    public async Task RunAsync_when_cancelled_before_it_starts_exits_Failed()
    {
        await using var schema = await TestSchema.CreateAsync([.. TestSchema.ShippedAll]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var run = await RunAsync(Status, schema.Open, cancellationToken: cancellation.Token);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.StartsWith("bf-maint failed: ", run.LoggedError, StringComparison.Ordinal);
    }



    private static BarefootDbContext NotAConnectionString(string connectionString)
    {
        throw new ArgumentException($"Not a connection string: '{connectionString}'.", nameof(connectionString));
    }



    [Fact]
    public async Task RunAsync_when_the_target_matches_no_migration_exits_Usage_without_touching_the_database()
    {
        var path = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}.db");

        var run = await RunAsync(["migrate", "--to", "NoSuchMigration"], _ => OnFile(path));

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Empty(run.Output);
        Assert.StartsWith("No migration matches 'NoSuchMigration'. This build ships: ", run.Error, StringComparison.Ordinal);
        Assert.False(File.Exists(path));
    }



    [Fact]
    public async Task RunAsync_when_the_first_attempt_to_open_fails_in_a_way_that_passes_opens_the_database_at_the_next()
    {
        var path = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}.db");
        await File.WriteAllBytesAsync(path, []);
        var waking = new FailsFirstOpen();

        try
        {
            var run = await RunAsync(Status, _ => OnFileThatWakes(path, waking));

            Assert.NotEqual(ExitCode.DatabaseUnavailable, run.ExitCode);
            Assert.DoesNotContain("could not be reached", run.Error, StringComparison.Ordinal);
            Assert.True(waking.HasFailed);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(path);
        }
    }



    private static BarefootDbContext OnFileThatWakes(string path, FailsFirstOpen waking)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite($"Data Source={path};Mode=ReadWrite", sqlite => sqlite.ExecutionStrategy(dependencies => new RetriesTimeouts(dependencies)))
            .AddInterceptors(waking)
            .Options;

        return new BarefootDbContext(options);
    }



    /// <summary>
    /// A database that is waking: the first attempt to open it fails with an error the strategy
    /// retries, and the next opens it.
    /// </summary>
    private sealed class FailsFirstOpen : DbConnectionInterceptor
    {
        public bool HasFailed { get; private set; }



        public override ValueTask<InterceptionResult> ConnectionOpeningAsync
        (
            DbConnection connection,
            ConnectionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        )
        {
            if (!HasFailed)
            {
                HasFailed = true;

                throw new TimeoutException("The database did not answer in time.");
            }

            return ValueTask.FromResult(result);
        }
    }



    private sealed class RetriesTimeouts(ExecutionStrategyDependencies dependencies)
        : ExecutionStrategy(dependencies, maxRetryCount: 2, maxRetryDelay: TimeSpan.FromMilliseconds(1))
    {
        protected override bool ShouldRetryOn(Exception exception)
        {
            return exception is TimeoutException;
        }
    }



    private static BarefootDbContext OnFile(string path)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite($"Data Source={path};Mode=ReadWrite")
            .Options;

        return new BarefootDbContext(options);
    }



    private static async Task<HostRun> RunAsync
    (
        string[] args,
        Func<string, BarefootDbContext> openContext,
        string? connectionString = ConnectionString,
        CancellationToken cancellationToken = default
    )
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>("ConnectionStrings:Barefoot", connectionString)])
            .Build();

        return await HostRun.StartAsync(args, configuration, openContext, cancellationToken);
    }
}
