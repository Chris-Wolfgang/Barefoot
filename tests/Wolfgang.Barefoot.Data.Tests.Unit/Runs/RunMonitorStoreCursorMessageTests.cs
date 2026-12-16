using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Data.Runs;

namespace Wolfgang.Barefoot.Data.Tests.Unit.Runs;

/// <summary>
/// A cursor for the run history whose sort value is not an instant is refused with a sentence that
/// says so (DESIGN §12). On SQLite.
/// </summary>
public sealed class RunMonitorStoreCursorMessageTests
{
    [Fact]
    public async Task ListHistoryAsync_when_the_cursor_holds_no_instant_says_so()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var context = database.NewContext();
        var store = new RunMonitorStore(context);
        var cursor = new PageCursor
        {
            Sort = RunLists.Latest.Text,
            IsBefore = false,
            SortValue = "not an instant",
            RowId = Guid.Parse("00000000-0000-4000-8000-000000000090"),
            FirstItemIndex = 25,
            TotalCount = 30,
        };

        var thrown = await Assert.ThrowsAsync<FormatException>
        (
            () => store.ListHistoryAsync(new PageQuery(RunLists.Latest, 25, cursor), CancellationToken.None)
        );

        Assert.Equal("The cursor's sort value is not an instant.", thrown.Message);
    }
}
