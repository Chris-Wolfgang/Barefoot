using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.AuditTrail.Entities;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit;

/// <summary>
/// A store save on a session that retries, when a write inside the save fails with an error the
/// strategy retries (Barefoot#900): the change itself, or the audit pass that follows it.
/// </summary>
public sealed class StoreSaveAuditPassTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private static readonly SystemAuditUserProvider Job = new("bf-sample-job");

    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");



    [Fact]
    public async Task SaveAsync_when_the_audit_pass_fails_once_says_so_and_does_not_report_a_save_that_stored_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();
        var failing = new FailsFirstInsertInto("audit_header");

        await using (var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now), failing))
        {
            var thrown = await Assert.ThrowsAsync<DbUpdateException>
            (
                () => new CatalogStore(audited).ApplyAsync(Added(Alpha), CancellationToken.None)
            );

            Assert.Contains("could not be committed", thrown.Message, StringComparison.Ordinal);
        }

        Assert.True(failing.HasFailed);

        await using var context = database.NewContext();
        Assert.Empty(await context.Airports.ToListAsync());
        Assert.Empty(await context.Set<AuditHeader>().ToListAsync());
        Assert.Empty(await context.CatalogRefreshes.ToListAsync());
    }



    [Fact]
    public async Task SaveAsync_when_the_change_fails_once_while_writing_writes_it_and_its_audit_rows_at_the_next_attempt()
    {
        await using var database = await TestDatabase.CreateAsync();
        var failing = new FailsFirstInsertInto("airport");

        await using (var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now), failing))
        {
            await new CatalogStore(audited).ApplyAsync(Added(Alpha), CancellationToken.None);
        }

        Assert.True(failing.HasFailed);

        await using var context = database.NewContext();
        Assert.Equal("AAA", (await context.Airports.SingleAsync()).Code);
        Assert.Equal("airport", (await context.Set<AuditHeader>().SingleAsync()).EntityTable);
        Assert.Single(await context.CatalogRefreshes.ToListAsync());
    }



    private static CatalogChanges<AirportSnapshotEntry> Added(AirportSnapshotEntry airport)
    {
        return new CatalogChanges<AirportSnapshotEntry>(Now, [airport], [], [], 0, RefusalReason: null);
    }



    /// <summary>
    /// Fails the first command that inserts into one table with an error the strategy retries.
    /// </summary>
    private sealed class FailsFirstInsertInto(string table) : DbCommandInterceptor
    {
        public bool HasFailed { get; private set; }



        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Fail(command);

            return ValueTask.FromResult(result);
        }



        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            Fail(command);

            return ValueTask.FromResult(result);
        }



        private void Fail(DbCommand command)
        {
            if (!HasFailed && command.CommandText.Contains($"INSERT INTO \"{table}\"", StringComparison.Ordinal))
            {
                HasFailed = true;

                throw new TimeoutException("The database did not answer in time.");
            }
        }
    }
}
