using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// With no open "offline" issue, the resorts back online are known from the one read of the issues:
/// the spans are not read at all. On SQLite, with a command interceptor.
/// </summary>
public sealed class RunNoticeStoreNoIssueTests
{
    [Fact]
    public async Task ReadResortsBackOnlineAsync_when_no_resort_is_named_offline_runs_one_command()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var counter = new Counter();
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(connection)
            .UseFreshModel()
            .AddInterceptors(counter)
            .Options;
        await using var context = new BarefootDbContext(options);
        await context.Database.EnsureCreatedAsync();
        counter.Count = 0;

        var back = await new RunNoticeStore(context).ReadResortsBackOnlineAsync(CancellationToken.None);

        Assert.Empty(back);
        Assert.Equal(1, counter.Count);
    }



    /// <summary>Counts the queries the context runs.</summary>
    private sealed class Counter : DbCommandInterceptor
    {
        public int Count { get; set; }



        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Count++;

            return ValueTask.FromResult(result);
        }
    }
}
