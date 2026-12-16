using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.Data.Digests;
using Wolfgang.Barefoot.Data.Runs;
using Wolfgang.Barefoot.Data.Searches;
using Wolfgang.Barefoot.Data.Users;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Paging;

/// <summary>
/// Each list counts its rows for the first page only; a later page takes the total its cursor carries,
/// so asking for it runs one count fewer (ADR 0012). On SQLite.
/// </summary>
public sealed class FirstPageCountTests
{
    private static readonly Guid RowId = Guid.Parse("00000000-0000-4000-8000-000000000090");



    [Fact]
    public async Task SearchStore_ListAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            SearchLists.ByName,
            "M",
            (context, query) => new SearchStore(context).ListAsync(Visibility.EveryOwner, new SearchFilter(), query, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    [Fact]
    public async Task UserStore_ListAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            UserLists.ByName,
            "M",
            (context, query) => new UserStore(context).ListAsync(new UserFilter(), query, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    [Fact]
    public async Task ReferenceDataStore_ListAirportsAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            ReferenceLists.ByCode,
            "MBJ",
            (context, query) => new ReferenceDataStore(context).ListAirportsAsync(find: null, query, withSearchCounts: false, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    [Fact]
    public async Task ReferenceDataStore_ListResortsAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            ReferenceLists.ByCode,
            "SRB",
            (context, query) => new ReferenceDataStore(context).ListResortsAsync(find: null, query, withSearchCounts: false, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    [Fact]
    public async Task RunMonitorStore_ListHistoryAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            RunLists.Latest,
            RunLists.SortValueOf(new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero)),
            (context, query) => new RunMonitorStore(context).ListHistoryAsync(query, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    [Fact]
    public async Task DeliveryStore_ListAsync_when_a_later_page_is_asked_for_does_not_count_again()
    {
        var saved = await CountsSavedAsync
        (
            DigestLists.NewestFirst,
            DigestLists.SortValueOf(new DateTimeOffset(2026, 11, 4, 6, 40, 0, TimeSpan.Zero)),
            (context, query) => new DeliveryStore(context).ListAsync(Visibility.EveryOwner, new DigestFilter(), query, CancellationToken.None)
        );

        Assert.Equal(1, saved);
    }



    /// <summary>
    /// How many fewer count queries the list runs for a later page than for the first one.
    /// </summary>
    private static async Task<int> CountsSavedAsync
    (
        PageSort sort,
        string sortValue,
        Func<BarefootDbContext, PageQuery, Task> list
    )
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var counter = new CountCounter();
        var options = new DbContextOptionsBuilder<BarefootDbContext>()
            .UseSqlite(connection)
            .UseFreshModel()
            .AddInterceptors(counter)
            .Options;

        await using (var setup = new BarefootDbContext(options))
        {
            await setup.Database.EnsureCreatedAsync();
        }

        var later = new PageCursor
        {
            Sort = sort.Text,
            IsBefore = false,
            SortValue = sortValue,
            RowId = RowId,
            FirstItemIndex = 25,
            TotalCount = 30,
        };

        counter.Counted = 0;
        await using (var context = new BarefootDbContext(options))
        {
            await list(context, new PageQuery(sort, 25, Cursor: null));
        }

        var first = counter.Counted;

        counter.Counted = 0;
        await using (var context = new BarefootDbContext(options))
        {
            await list(context, new PageQuery(sort, 25, later));
        }

        return first - counter.Counted;
    }



    /// <summary>Counts the commands that count rows.</summary>
    private sealed class CountCounter : DbCommandInterceptor
    {
        public int Counted { get; set; }



        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default
        )
        {
            Note(command);

            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }



        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync
        (
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default
        )
        {
            Note(command);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }



        private void Note(DbCommand command)
        {
            if (command.CommandText.Contains("COUNT(", StringComparison.OrdinalIgnoreCase))
            {
                Counted++;
            }
        }
    }
}
