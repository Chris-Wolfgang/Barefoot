using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class KeysetSliceTests
{
    private static readonly PageSort ByName = new("name", IsDescending: false);

    private static readonly PageSort ByNameDescending = new("name", IsDescending: true);

    private static readonly Row[] Rows =
    [
        new("c", Id(3)),
        new("a", Id(1)),
        new("b", Id(5)),
        new("b", Id(2)),
        new("d", Id(4)),
    ];



    [Fact]
    public void Of_when_the_first_page_is_asked_for_orders_by_the_value_then_the_id()
    {
        var page = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 3, Cursor: null), KeyOf);

        Assert.Equal([Id(1), Id(2), Id(5)], page.Items.Select(row => row.RowId));
        Assert.Equal(5, page.TotalCount);
        Assert.NotNull(page.NextCursor);
        Assert.Null(page.PreviousCursor);
    }



    [Fact]
    public void Of_when_a_next_cursor_is_followed_gives_the_rows_after_it()
    {
        var first = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 2, Cursor: null), KeyOf);

        var second = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 2, Read(first.NextCursor)), KeyOf);

        Assert.Equal([Id(5), Id(3)], second.Items.Select(row => row.RowId));
        Assert.Equal(2, second.FirstItemIndex);
        Assert.NotNull(second.NextCursor);
        Assert.NotNull(second.PreviousCursor);
    }



    [Fact]
    public void Of_when_a_previous_cursor_is_followed_gives_the_rows_before_it_in_list_order()
    {
        var first = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 2, Cursor: null), KeyOf);
        var second = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 2, Read(first.NextCursor)), KeyOf);

        var back = KeysetSlice.Of(Rows, new PageQuery(ByName, Size: 2, Read(second.PreviousCursor)), KeyOf);

        Assert.Equal([Id(1), Id(2)], back.Items.Select(row => row.RowId));
        Assert.Equal(0, back.FirstItemIndex);
        Assert.Null(back.PreviousCursor);
    }



    [Fact]
    public void Of_when_the_order_is_descending_gives_the_largest_value_first_and_pages_on()
    {
        var first = KeysetSlice.Of(Rows, new PageQuery(ByNameDescending, Size: 2, Cursor: null), KeyOf);
        var second = KeysetSlice.Of(Rows, new PageQuery(ByNameDescending, Size: 2, Read(first.NextCursor)), KeyOf);

        Assert.Equal([Id(4), Id(3)], first.Items.Select(row => row.RowId));
        Assert.Equal([Id(5), Id(2)], second.Items.Select(row => row.RowId));
    }



    [Fact]
    public void Of_when_any_argument_is_null_throws()
    {
        var query = new PageQuery(ByName, Size: 2, Cursor: null);

        Assert.Throws<ArgumentNullException>("rows", () => KeysetSlice.Of<Row>(rows: null!, query, KeyOf));
        Assert.Throws<ArgumentNullException>("query", () => KeysetSlice.Of(Rows, query: null!, KeyOf));
        Assert.Throws<ArgumentNullException>("keyOf", () => KeysetSlice.Of(Rows, query, keyOf: null!));
    }



    [Fact]
    public void Amount_when_amounts_differ_in_size_sorts_as_text_as_they_do_as_numbers()
    {
        Assert.Equal("0000000000000999.5000", KeysetSlice.Amount(999.5m));
        Assert.True(string.CompareOrdinal(KeysetSlice.Amount(999.5m), KeysetSlice.Amount(1000m)) < 0);
    }



    [Fact]
    public void Date_when_given_a_date_writes_it_year_first()
    {
        Assert.Equal("2027-02-09", KeysetSlice.Date(new DateOnly(2027, 2, 9)));
    }



    [Fact]
    public void Instant_when_given_an_offset_writes_the_utc_time_to_the_tick()
    {
        var instant = new DateTimeOffset(2026, 11, 4, 1, 40, 0, TimeSpan.FromHours(-5)).AddTicks(1);

        Assert.Equal("2026-11-04T06:40:00.0000001", KeysetSlice.Instant(instant));
    }



    private static (string SortValue, Guid RowId) KeyOf(Row row)
    {
        return (row.Name, row.RowId);
    }



    private static PageCursor Read(string? text)
    {
        Assert.True(PageCursor.TryDecode(text, out var cursor));

        return cursor;
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }



    private sealed record Row(string Name, Guid RowId);
}
