using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

/// <summary>
/// A <c>before</c> cursor carries the position of the row it continues from, so a page opened with
/// it is placed right when the caller asks for another page size than the page that issued it
/// (Barefoot#898). The list is a to j, ten rows.
/// </summary>
public sealed class PageSliceResizeTests
{
    private static readonly PageSort ByName = new("name", IsDescending: false);

    private static readonly IReadOnlyList<Row> Whole = Rows("a", "b", "c", "d", "e", "f", "g", "h", "i", "j");



    [Fact]
    public void Of_when_a_page_goes_back_with_a_larger_size_places_it_before_the_anchor()
    {
        var after = Cursor("d", isBefore: false, firstItemIndex: 4);
        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, after), Rows("e", "f", "g"), countedTotal: 0, KeyOf);

        var back = PageSlice.Of(new PageQuery(ByName, Size: 3, Read(page.PreviousCursor)), Rows("d", "c", "b", "a"), countedTotal: 0, KeyOf);

        Assert.Equal(["b", "c", "d"], back.Items.Select(row => row.Name));
        Assert.Equal(1, back.FirstItemIndex);
        Assert.Equal(Cursor("d", isBefore: false, firstItemIndex: 4), Read(back.NextCursor));
        Assert.Equal(Cursor("b", isBefore: true, firstItemIndex: 1), Read(back.PreviousCursor));
    }



    [Fact]
    public void Of_when_a_page_goes_back_with_a_smaller_size_places_it_before_the_anchor()
    {
        var after = Cursor("e", isBefore: false, firstItemIndex: 5);
        var page = PageSlice.Of(new PageQuery(ByName, Size: 5, after), Rows("f", "g", "h", "i", "j"), countedTotal: 0, KeyOf);

        var back = PageSlice.Of(new PageQuery(ByName, Size: 2, Read(page.PreviousCursor)), Rows("e", "d", "c"), countedTotal: 0, KeyOf);

        Assert.Equal(["d", "e"], back.Items.Select(row => row.Name));
        Assert.Equal(3, back.FirstItemIndex);
        Assert.Equal(Cursor("e", isBefore: false, firstItemIndex: 5), Read(back.NextCursor));
        Assert.Equal(Cursor("d", isBefore: true, firstItemIndex: 3), Read(back.PreviousCursor));
    }



    [Fact]
    public void Of_when_a_before_cursor_carries_a_position_below_the_rows_returned_starts_at_zero()
    {
        var before = Cursor("d", isBefore: true, firstItemIndex: 1);

        var page = PageSlice.Of(new PageQuery(ByName, Size: 2, before), Rows("c", "b", "a"), countedTotal: 0, KeyOf);

        Assert.Equal(["b", "c"], page.Items.Select(row => row.Name));
        Assert.Equal(0, page.FirstItemIndex);
    }



    [Fact]
    public void Of_when_a_caller_pages_through_a_list_changing_the_size_reports_every_row_at_its_position()
    {
        var first = KeysetSlice.Of(Whole, new PageQuery(ByName, Size: 4, Cursor: null), KeyOf);
        var second = KeysetSlice.Of(Whole, new PageQuery(ByName, Size: 3, Read(first.NextCursor)), KeyOf);
        var backOne = KeysetSlice.Of(Whole, new PageQuery(ByName, Size: 2, Read(second.PreviousCursor)), KeyOf);
        var backTwo = KeysetSlice.Of(Whole, new PageQuery(ByName, Size: 1, Read(backOne.PreviousCursor)), KeyOf);
        var forward = KeysetSlice.Of(Whole, new PageQuery(ByName, Size: 5, Read(backTwo.NextCursor)), KeyOf);

        Assert.Equal
        (
            new[] { (0, "a"), (4, "e"), (2, "c"), (1, "b"), (2, "c") },
            new[] { first, second, backOne, backTwo, forward }.Select(page => (page.FirstItemIndex, page.Items[0].Name))
        );
        Assert.All
        (
            new[] { first, second, backOne, backTwo, forward },
            page => Assert.Equal
            (
                Whole.Skip(page.FirstItemIndex).Take(page.Items.Count),
                page.Items
            )
        );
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



    private static PageCursor Cursor(string name, bool isBefore, int firstItemIndex)
    {
        return new PageCursor
        {
            Sort = "name",
            IsBefore = isBefore,
            SortValue = name,
            RowId = IdOf(name),
            FirstItemIndex = firstItemIndex,
            TotalCount = 10,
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
