using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Wolfgang.AuditTrail;
using Wolfgang.Barefoot.Data.Audit;

namespace Wolfgang.Barefoot.Data.Tests.Unit;

/// <summary>
/// An empty Barefoot database in memory, on SQLite. It lives as long as its connection, so every
/// context made from it sees the same rows.
/// </summary>
internal sealed class TestDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection;

    private readonly DbContextOptions<BarefootDbContext> _options;



    private TestDatabase(SqliteConnection connection)
    {
        _connection = connection;
        _options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(connection)
            .UseFreshModel()
            .Options;
    }



    /// <summary>Opens a database and creates every table of the model in it.</summary>
    public static async Task<TestDatabase> CreateAsync()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();

        var database = new TestDatabase(connection);

        await using var context = database.NewContext();
        await context.Database.EnsureCreatedAsync();

        return database;
    }



    /// <summary>A context of its own, with nothing tracked, over the same rows.</summary>
    public BarefootDbContext NewContext()
    {
        return new BarefootDbContext(_options);
    }



    /// <summary>
    /// A session that runs something once, just before its first save reaches the database: what
    /// another session does between this one's read and its write.
    /// </summary>
    public BarefootDbContext NewContextThatIsOvertaken(Func<TestDatabase, Task> meanwhile)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(_connection)
            .UseFreshModel()
            .AddInterceptors(new Overtaken(() => meanwhile(this)))
            .Options;

        return new BarefootDbContext(options);
    }


    /// <summary>
    /// A context on the same database that writes the audit trail (Barefoot#64).
    /// </summary>
    /// <param name="userProvider">Says who makes the changes.</param>
    /// <param name="clock">Tells when a change was made.</param>
    public BarefootDbContext NewAuditedContext(IAuditUserProvider userProvider, TimeProvider clock)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(_connection)
            .UseFreshModel()
            .UseAuditTrail(userProvider, clock)
            .Options;

        return new BarefootDbContext(options);
    }



    /// <summary>
    /// A session that runs something once, just before it opens its first transaction: what
    /// another session commits between this one's read and a write it makes in a transaction.
    /// </summary>
    public BarefootDbContext NewContextThatIsOvertakenBeforeItsTransaction(Func<TestDatabase, Task> meanwhile)
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(_connection)
            .UseFreshModel()
            .AddInterceptors(new OvertakenBeforeTransaction(() => meanwhile(this)))
            .Options;

        return new BarefootDbContext(options);
    }



    /// <summary>
    /// A session that writes the audit trail on a provider that says it retries on failure, as the
    /// SQL Server sessions do. It retries a <see cref="TimeoutException"/>, which <paramref name="failing"/>
    /// can throw to stand for a failure that passes.
    /// </summary>
    public BarefootDbContext NewRetryingAuditedContext
    (
        IAuditUserProvider userProvider,
        TimeProvider clock,
        params IInterceptor[] failing
    )
    {
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(_connection, sqlite => sqlite.ExecutionStrategy(dependencies => new RetriesTimeouts(dependencies)))
            .UseFreshModel()
            .UseAuditTrail(userProvider, clock)
            .AddInterceptors(failing)
            .Options;

        return new BarefootDbContext(options);
    }



    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _connection.DisposeAsync();
    }



    private sealed class Overtaken : SaveChangesInterceptor
    {
        private Func<Task>? _meanwhile;



        public Overtaken(Func<Task> meanwhile)
        {
            _meanwhile = meanwhile;
        }



        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync
        (
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            if (_meanwhile is { } meanwhile)
            {
                _meanwhile = null;
                await meanwhile();
            }

            return result;
        }
    }



    private sealed class OvertakenBeforeTransaction : DbTransactionInterceptor
    {
        private Func<Task>? _meanwhile;



        public OvertakenBeforeTransaction(Func<Task> meanwhile)
        {
            _meanwhile = meanwhile;
        }



        public override async ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync
        (
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default
        )
        {
            if (_meanwhile is { } meanwhile)
            {
                _meanwhile = null;
                await meanwhile();
            }

            return result;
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
}
