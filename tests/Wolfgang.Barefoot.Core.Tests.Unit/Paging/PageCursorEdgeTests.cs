using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

/// <summary>
/// A cursor at the very start of a list, or of a list that was empty when it was counted, reads back
/// (ADR 0012 §5).
/// </summary>
public sealed class PageCursorEdgeTests
{
    [Fact]
    public void TryDecode_when_the_cursor_opens_the_first_row_of_an_empty_count_reads_it_back()
    {
        var cursor = new PageCursor
        {
            Sort = "code",
            IsBefore = true,
            SortValue = "AAA",
            RowId = Guid.Parse("0f1e2d3c-4b5a-4968-8776-655443322110"),
            FirstItemIndex = 0,
            TotalCount = 0,
        };

        Assert.True(PageCursor.TryDecode(cursor.Encode(), out var read));
        Assert.Equal(cursor, read);
    }
}
