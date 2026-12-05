using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageSliceTests
{
    private static readonly PageSort ByName = new("name", IsDescending: false);



    [Fact]
    public void Of_when_the_first_page_is_not_the_last_gives_a_next_cursor_and_no_previous_one()
    {
        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, Cursor: null), Rows("a", "b", "c"), countedTotal: 5, KeyOf);

        Assert.Equal(["a", "b"], page.Items.Select(row => row.Name));
        Assert.Null(page.PreviousCursor);
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(Cursor("b", isBefore: false, firstItemIndex: 2, total: 5), Read(page.NextCursor));
    }



    [Fact]
    public void Of_when_the_first_page_is_the_whole_list_gives_no_cursor()
    {
        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, Cursor: null), Rows("a", "b"), countedTotal: 2, KeyOf);

        Assert.Equal(2, page.Items.Count);
        Assert.Null(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public void Of_when_a_later_page_goes_on_gives_both_cursors_and_carries_the_total_of_the_cursor()
    {
        var after = Cursor("b", isBefore: false, firstItemIndex: 2, total: 5);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, after), Rows("c", "d", "e"), countedTotal: 999, KeyOf);

        Assert.Equal(["c", "d"], page.Items.Select(row => row.Name));
        Assert.Equal(2, page.FirstItemIndex);
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(Cursor("d", isBefore: false, firstItemIndex: 4, total: 5), Read(page.NextCursor));
        Assert.Equal(Cursor("c", isBefore: true, firstItemIndex: 0, total: 5), Read(page.PreviousCursor));
    }



    [Fact]
    public void Of_when_the_last_page_is_reached_gives_a_previous_cursor_only()
    {
        var after = Cursor("d", isBefore: false, firstItemIndex: 4, total: 5);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, after), Rows("e"), countedTotal: 0, KeyOf);

        Assert.Equal(["e"], page.Items.Select(row => row.Name));
        Assert.Equal(4, page.FirstItemIndex);
        Assert.Null(page.NextCursor);
        Assert.Equal(Cursor("e", isBefore: true, firstItemIndex: 2, total: 5), Read(page.PreviousCursor));
    }



    [Fact]
    public void Of_when_going_back_puts_the_rows_in_the_order_of_the_list_again()
    {
        var before = Cursor("e", isBefore: true, firstItemIndex: 2, total: 5);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, before), Rows("d", "c", "b"), countedTotal: 0, KeyOf);

        Assert.Equal(["c", "d"], page.Items.Select(row => row.Name));
        Assert.Equal(2, page.FirstItemIndex);
        Assert.Equal(Cursor("d", isBefore: false, firstItemIndex: 4, total: 5), Read(page.NextCursor));
        Assert.Equal(Cursor("c", isBefore: true, firstItemIndex: 0, total: 5), Read(page.PreviousCursor));
    }



    [Fact]
    public void Of_when_going_back_reaches_the_start_is_at_position_zero_with_a_next_cursor_only()
    {
        var before = Cursor("c", isBefore: true, firstItemIndex: 1, total: 5);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, before), Rows("b", "a"), countedTotal: 0, KeyOf);

        Assert.Equal(["a", "b"], page.Items.Select(row => row.Name));
        Assert.Equal(0, page.FirstItemIndex);
        Assert.Null(page.PreviousCursor);
        Assert.Equal(Cursor("b", isBefore: false, firstItemIndex: 2, total: 5), Read(page.NextCursor));
    }



    [Fact]
    public void Of_when_a_cursor_carries_the_largest_position_gives_a_next_cursor_that_stays_there()
    {
        var after = Cursor("b", isBefore: false, firstItemIndex: int.MaxValue, total: 5);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, after), Rows("c", "d", "e"), countedTotal: 0, KeyOf);

        Assert.Equal(int.MaxValue, page.FirstItemIndex);
        Assert.Equal(Cursor("d", isBefore: false, firstItemIndex: int.MaxValue, total: 5), Read(page.NextCursor));
        Assert.Equal(Cursor("c", isBefore: true, firstItemIndex: int.MaxValue - 2, total: 5), Read(page.PreviousCursor));
    }



    [Fact]
    public void Of_when_nothing_was_fetched_gives_an_empty_page_without_cursors()
    {
        var first = PageSlice.Of(new PageQuery(ByName, Size: 2, Cursor: null), Rows(), countedTotal: 0, KeyOf);
        var later = PageSlice.Of(new PageQuery(ByName, Size: 2, Cursor("z", isBefore: false, firstItemIndex: 5, total: 5)), Rows(), countedTotal: 0, KeyOf);

        Assert.Empty(first.Items);
        Assert.Null(first.NextCursor);
        Assert.Null(first.PreviousCursor);
        Assert.Equal(0, first.TotalCount);
        Assert.Empty(later.Items);
        Assert.Null(later.NextCursor);
        Assert.Null(later.PreviousCursor);
        Assert.Equal(5, later.FirstItemIndex);
        Assert.Equal(5, later.TotalCount);
    }



    [Fact]
    public void Of_when_the_sort_is_descending_binds_the_cursors_to_it()
    {
        var newest = new PageSort("name", IsDescending: true);

        var page = PageSlice.Of(new PageQuery(newest, Size: 1, Cursor: null), Rows("b", "a"), countedTotal: 2, KeyOf);

        Assert.Equal("-name", Read(page.NextCursor).Sort);
    }



    [Fact]
    public void Of_when_a_part_is_missing_throws()
    {
        var query = new PageQuery(ByName, Size: 2, Cursor: null);

        Assert.Throws<ArgumentNullException>("query", () => PageSlice.Of(null!, Rows(), countedTotal: 0, KeyOf));
        Assert.Throws<ArgumentNullException>("fetched", () => PageSlice.Of<Row>(query, null!, countedTotal: 0, KeyOf));
        Assert.Throws<ArgumentNullException>("keyOf", () => PageSlice.Of(query, Rows(), countedTotal: 0, null!));
    }



    private static (string SortValue, Guid RowId) KeyOf(Row row)
    {
        return (row.Name, row.Id);
    }



    private static PageCursor Read(string? text)
    {
        Assert.True(PageCursor.TryDecode(text, out var cursor));
        Assert.NotNull(cursor);

        return cursor;
    }



    private static PageCursor Cursor
    (
        string name,
        bool isBefore,
        int firstItemIndex,
        int total
    )
    {
        return new PageCursor
        {
            Sort = "name",
            IsBefore = isBefore,
            SortValue = name,
            RowId = IdOf(name),
            FirstItemIndex = firstItemIndex,
            TotalCount = total,
        };
    }



    private static List<Row> Rows(params string[] names)
    {
        return names
            .Select(name => new Row(IdOf(name), name))
            .ToList();
    }



    private static Guid IdOf(string name)
    {
        return new Guid(name[0], 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    private sealed record Row(Guid Id, string Name);
}
