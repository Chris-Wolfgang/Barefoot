using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Data.Readiness;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Readiness;

public sealed class ConnectionFailureRecorderTests
{
    [Fact]
    public void Last_when_no_attempt_has_failed_is_null()
    {
        Assert.Null(new ConnectionFailureRecorder().Last);
    }



    [Fact]
    public void Of_when_the_context_is_null_throws_ArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => ConnectionFailureRecorder.Of(null!));
    }



    [Fact]
    public async Task Of_when_the_options_have_no_interceptor_is_null()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        Assert.Null(ConnectionFailureRecorder.Of(context));
    }



    [Fact]
    public async Task Of_when_the_options_have_another_interceptor_only_is_null()
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(MissingFile())
            .AddInterceptors(new OtherInterceptor())
            .Options;
        await using var context = new BarefootDbContext(options);

        Assert.Null(ConnectionFailureRecorder.Of(context));
    }



    [Fact]
    public async Task Of_when_the_options_have_a_recorder_gives_that_recorder()
    {
        var recorder = new ConnectionFailureRecorder();
        await using var context = OnMissingFile(recorder);

        Assert.Same(recorder, ConnectionFailureRecorder.Of(context));
    }



    [Fact]
    public async Task ConnectionFailedAsync_when_a_connection_cannot_be_opened_keeps_what_was_thrown()
    {
        var recorder = new ConnectionFailureRecorder();
        await using var context = OnMissingFile(recorder);

        var thrown = await Assert.ThrowsAsync<SqliteException>(() => context.Database.OpenConnectionAsync());

        Assert.Same(thrown, recorder.Last);
    }



    [Fact]
    public async Task ConnectionFailed_when_a_connection_cannot_be_opened_keeps_what_was_thrown()
    {
        var recorder = new ConnectionFailureRecorder();
        await using var context = OnMissingFile(recorder);

        var thrown = Assert.Throws<SqliteException>(() => context.Database.OpenConnection());

        Assert.Same(thrown, recorder.Last);
    }



    [Fact]
    public async Task ConnectionFailedAsync_when_the_event_data_is_null_throws_ArgumentNullException()
    {
        await using var connection = new SqliteConnection(MissingFile());

        await Assert.ThrowsAsync<ArgumentNullException>
        (
            () => new ConnectionFailureRecorder().ConnectionFailedAsync(connection, null!)
        );
    }



    [Fact]
    public async Task ConnectionFailed_when_the_event_data_is_null_throws_ArgumentNullException()
    {
        await using var connection = new SqliteConnection(MissingFile());

        Assert.Throws<ArgumentNullException>(() => new ConnectionFailureRecorder().ConnectionFailed(connection, null!));
    }



    private static BarefootDbContext OnMissingFile(ConnectionFailureRecorder recorder)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(MissingFile())
            .AddInterceptors(recorder)
            .Options;

        return new BarefootDbContext(options);
    }



    /// <summary>
    /// A connection string to a file that does not exist, opened in a mode that does not create it.
    /// </summary>
    private static string MissingFile()
    {
        return new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(Path.GetTempPath(), $"barefoot-{Guid.NewGuid():N}.db"),
            Mode = SqliteOpenMode.ReadWrite,
            Pooling = false,
        }.ConnectionString;
    }



    private sealed class OtherInterceptor : Microsoft.EntityFrameworkCore.Diagnostics.DbCommandInterceptor;
}
