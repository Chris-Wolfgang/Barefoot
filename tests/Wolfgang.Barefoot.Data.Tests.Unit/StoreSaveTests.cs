using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.AuditTrail.Entities;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Audit;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Data.Tests.Unit;

/// <summary>
/// A store saves audited rows on a session whose provider retries on failure (ADR 0001 §1;
/// Barefoot#64). On SQLite, with a strategy that says it retries and retries a time-out.
/// </summary>
public sealed class StoreSaveTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 4, 5, 6, 7, TimeSpan.Zero);

    private static readonly SystemAuditUserProvider Job = new("bf-sample-job");

    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");



    [Fact]
    public async Task SaveChangesAsync_when_the_session_retries_and_the_change_is_audited_is_refused_outside_the_strategy()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now));
        audited.Airports.Add
        (
            new Airport
            {
                Id = Guid.Parse("2b3c4d5e-6f70-4a81-9b92-a3b4c5d6e7f8"),
                Code = "AAA",
                Name = "Alpha Field",
                City = "Alphaville",
                Country = "Exampleland",
                FirstSeenUtc = Now,
            }
        );

        await Assert.ThrowsAsync<InvalidOperationException>(() => audited.SaveChangesAsync());
    }



    [Fact]
    public async Task SaveAsync_when_the_session_retries_stores_the_change_and_its_audit_rows_together()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now)))
        {
            await new CatalogStore(audited).ApplyAsync(Added(Alpha), CancellationToken.None);

            Assert.False(audited.ChangeTracker.HasChanges());
            Assert.Null(audited.Database.CurrentTransaction);
        }

        await using var context = database.NewContext();
        Assert.Equal("AAA", (await context.Airports.SingleAsync()).Code);
        Assert.Equal("airport", (await context.Set<AuditHeader>().SingleAsync()).EntityTable);
    }



    [Fact]
    public async Task SaveAsync_when_the_session_retries_and_the_change_fails_stores_neither_it_nor_an_audit_row()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var first = database.NewRetryingAuditedContext(Job, TestClock.At(Now)))
        {
            await new CatalogStore(first).ApplyAsync(Added(Alpha), CancellationToken.None);
        }

        await using (var second = database.NewRetryingAuditedContext(Job, TestClock.At(Now)))
        {
            // The catalog was read before the first session added the airport, as a refresh that
            // races another would have read it: the store is told to add a code that is there.
            await Assert.ThrowsAsync<DbUpdateException>
            (
                () => new CatalogStore(second).ApplyAsync(Added(Alpha with { Name = "Other" }), CancellationToken.None)
            );
        }

        await using var context = database.NewContext();
        Assert.Equal("Alpha Field", (await context.Airports.SingleAsync()).Name);
        Assert.Single(await context.Set<AuditHeader>().ToListAsync());
        Assert.Single(await context.CatalogRefreshes.ToListAsync());
    }



    [Fact]
    public async Task SaveAsync_when_writing_fails_in_a_way_that_passes_writes_the_change_at_the_next_attempt()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now), new FailsOnce(atCommit: false)))
        {
            await new CatalogStore(audited).ApplyAsync(Added(Alpha), CancellationToken.None);
        }

        await using var context = database.NewContext();
        Assert.Equal("AAA", (await context.Airports.SingleAsync()).Code);
        Assert.Single(await context.Set<AuditHeader>().ToListAsync());
    }



    [Fact]
    public async Task SaveAsync_when_the_commit_fails_says_so_and_does_not_report_a_save_that_stored_nothing()
    {
        await using var database = await TestDatabase.CreateAsync();

        await using (var audited = database.NewRetryingAuditedContext(Job, TestClock.At(Now), new FailsOnce(atCommit: true)))
        {
            var thrown = await Assert.ThrowsAsync<DbUpdateException>
            (
                () => new CatalogStore(audited).ApplyAsync(Added(Alpha), CancellationToken.None)
            );

            Assert.Contains("could not be committed", thrown.Message, StringComparison.Ordinal);
        }

        await using var context = database.NewContext();
        Assert.Empty(await context.Airports.ToListAsync());
        Assert.Empty(await context.Set<AuditHeader>().ToListAsync());
    }



    private static CatalogChanges<AirportSnapshotEntry> Added(AirportSnapshotEntry airport)
    {
        return new CatalogChanges<AirportSnapshotEntry>(Now, [airport], [], [], 0, RefusalReason: null);
    }



    /// <summary>
    /// Fails the first transaction of a session with an error the strategy retries: when it begins,
    /// before anything is written, or when it commits.
    /// </summary>
    private sealed class FailsOnce(bool atCommit) : DbTransactionInterceptor
    {
        private bool _hasFailed;



        public override ValueTask<InterceptionResult<DbTransaction>> TransactionStartingAsync
        (
            DbConnection connection,
            TransactionStartingEventData eventData,
            InterceptionResult<DbTransaction> result,
            CancellationToken cancellationToken = default
        )
        {
            Fail(when: !atCommit);

            return ValueTask.FromResult(result);
        }



        public override ValueTask<InterceptionResult> TransactionCommittingAsync
        (
            DbTransaction transaction,
            TransactionEventData eventData,
            InterceptionResult result,
            CancellationToken cancellationToken = default
        )
        {
            Fail(when: atCommit);

            return ValueTask.FromResult(result);
        }



        private void Fail(bool when)
        {
            if (when && !_hasFailed)
            {
                _hasFailed = true;

                throw new TimeoutException("The database did not answer in time.");
            }
        }
    }
}
