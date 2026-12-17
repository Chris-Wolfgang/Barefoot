using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Digests;

/// <summary>
/// A digest for a search that is not part of the run is refused with a sentence that names both,
/// and one for a search already aggregated is turned down on the read alone, without a write
/// (ADR 0006 §1). On SQLite.
/// </summary>
public sealed class DigestStoreEarlyOutTests
{
    private static readonly Guid Owner = Id(1);

    private static readonly Guid SearchId = Id(10);

    private static readonly Guid RunId = Id(40);

    private static readonly DateTimeOffset Now = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public async Task StoreAsync_when_the_search_is_not_part_of_the_run_names_both()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => new DigestStore(context).StoreAsync(Digest(), CancellationToken.None));

        Assert.Equal($"The search {SearchId} is not part of the run {RunId}.", thrown.Message);
    }



    [Theory]
    [InlineData(SearchRunStage.Aggregated)]
    [InlineData(SearchRunStage.Emailed)]
    public async Task StoreAsync_when_the_search_is_aggregated_already_runs_nothing_after_the_read(SearchRunStage stage)
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var counter = new CommandCounter();
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(connection)
            .UseFreshModel()
            .AddInterceptors(counter)
            .Options;

        await using (var seed = new BarefootDbContext(options))
        {
            await seed.Database.EnsureCreatedAsync();
            Seed(seed, stage);
            await seed.SaveChangesAsync();
        }

        counter.Counted = 0;
        bool stored;
        await using (var context = new BarefootDbContext(options))
        {
            stored = await new DigestStore(context).StoreAsync(Digest(), CancellationToken.None);
        }

        Assert.False(stored);
        Assert.Equal(1, counter.Counted);
    }



    private static void Seed(BarefootDbContext seed, SearchRunStage stage)
    {
        seed.AppUsers.Add(new AppUser { Oid = Owner, DisplayName = "Pat Example", Email = "pat@example.com", LastSeenUtc = Now });
        seed.SearchMatrices.Add
        (
            new SearchMatrix
            {
                Id = SearchId,
                OwnerId = Owner,
                Name = "Winter week",
                NormalizedName = SearchMatrix.NormalizeName("Winter week"),
                Brand = Brand.Sandals,
                Status = SearchStatus.Active,
                NightCount = 7,
                AdultCount = 2,
                WindowKind = WindowKind.Recurring,
                CreatedUtc = Now,
            }
        );
        seed.Runs.Add(new Run { Id = RunId, Trigger = "schedule", Status = RunStatus.InProgress, StartedUtc = Now });
        seed.MatrixRuns.Add
        (
            new MatrixRun
            {
                Id = Id(50),
                RunId = RunId,
                SearchMatrixId = SearchId,
                FirstCheckIn = new DateOnly(2027, 1, 9),
                LastCheckIn = new DateOnly(2027, 1, 9),
                Stage = stage,
            }
        );
    }



    private static DigestToStore Digest()
    {
        return new DigestToStore
        {
            RunId = RunId,
            SearchId = SearchId,
            CreatedUtc = Now.AddMinutes(9),
            Subject = "Winter week: from $6,142",
            HtmlBody = "<p>From $6,142.</p>",
            TextBody = "From $6,142.",
            Addresses = [new DigestAddress(Owner, "pat@example.com")],
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    /// <summary>Counts every command sent to the database.</summary>
    private sealed class CommandCounter : DbCommandInterceptor
    {
        public int Counted { get; set; }



        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Counted++;

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }



        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            Counted++;

            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }



        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default
        )
        {
            Counted++;

            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
