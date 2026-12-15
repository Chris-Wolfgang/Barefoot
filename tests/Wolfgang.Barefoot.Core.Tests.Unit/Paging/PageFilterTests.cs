using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageFilterTests
{
    private static readonly string[] Fields = ["name"];

    private static readonly PageSort ByName = new("name", IsDescending: false);



    [Fact]
    public void Of_when_the_filters_are_the_same_gives_the_same_fingerprint()
    {
        Assert.Equal
        (
            PageFilter.Of("pat", "Active", null),
            PageFilter.Of("pat", "Active", null)
        );
    }



    [Theory]
    [InlineData("ab", "c", "a", "bc")]
    [InlineData("pat", null, "pat", "")]
    [InlineData("pat", "Active", "pat", "Inactive")]
    [InlineData("Active", "pat", "pat", "Active")]
    public void Of_when_the_filters_differ_gives_different_fingerprints(string? first1, string? first2, string? second1, string? second2)
    {
        Assert.NotEqual
        (
            PageFilter.Of(first1, first2),
            PageFilter.Of(second1, second2)
        );
    }



    [Fact]
    public void Of_when_the_text_is_long_gives_short_text_a_url_can_carry()
    {
        var fingerprint = PageFilter.Of(new string('x', 500));

        Assert.Matches("^[A-Za-z0-9_-]{16}$", fingerprint);
    }



    [Fact]
    public void Of_when_given_no_part_or_an_unset_one_differs_from_None()
    {
        Assert.NotEqual(PageFilter.None, PageFilter.Of());
        Assert.NotEqual(PageFilter.None, PageFilter.Of(null));
    }



    [Fact]
    public void Encode_when_the_cursor_has_filters_carries_them_through_its_text()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.True(PageCursor.TryDecode(cursor.Encode(), out var read));
        Assert.Equal(cursor, read);
    }



    [Fact]
    public void TryDecode_when_the_text_has_no_filters_reads_them_as_None()
    {
        // The text of a cursor issued before cursors carried a fingerprint: it has no "F".
        var text = Convert
            .ToBase64String("""{"S":"name","B":false,"V":"a","R":"00000000-0000-0000-0000-000000000001","I":2,"N":5}"""u8)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        Assert.True(PageCursor.TryDecode(text, out var read));
        Assert.Equal(PageFilter.None, read.Filter);
    }



    [Fact]
    public void TryResolve_when_given_filters_gives_them_to_the_query()
    {
        var filter = PageFilter.Of("pat");

        Assert.True(PageQuery.TryResolve(new PageRequest(), Fields, ByName, filter, out var query));
        Assert.Equal(filter, query.Filter);
    }



    [Fact]
    public void TryResolve_when_the_cursor_has_the_same_filters_accepts_it()
    {
        var filter = PageFilter.Of("pat");
        var cursor = Cursor(filter);

        Assert.True(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, filter, out var query));
        Assert.Equal(cursor, query.Cursor);
    }



    [Fact]
    public void TryResolve_when_the_cursor_has_other_filters_refuses_it()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, PageFilter.Of("sam"), out _));
    }



    [Fact]
    public void TryResolve_when_nothing_narrows_the_list_refuses_a_cursor_with_filters()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, out _));
    }



    [Fact]
    public void TryResolve_when_the_list_is_narrowed_refuses_a_cursor_without_filters()
    {
        var cursor = Cursor(PageFilter.None);

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, PageFilter.Of("pat"), out _));
    }



    [Fact]
    public void TryResolve_when_the_fingerprint_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>
        (
            () => PageQuery.TryResolve(new PageRequest(), Fields, ByName, filter: null!, out _)
        );
    }



    [Fact]
    public void Of_when_the_query_has_filters_writes_them_into_both_cursors()
    {
        var filter = PageFilter.Of("pat");
        var after = Cursor(filter);
        var query = new PageQuery(ByName, Size: 1, after) { Filter = filter };
        string[] rows = ["b", "c"];

        var page = PageSlice.Of(query, rows, countedTotal: 0, row => (row, Guid.Empty));

        Assert.True(PageCursor.TryDecode(page.NextCursor, out var next));
        Assert.True(PageCursor.TryDecode(page.PreviousCursor, out var previous));
        Assert.Equal(filter, next.Filter);
        Assert.Equal(filter, previous.Filter);
    }



    private static PageCursor Cursor(string filter)
    {
        return new PageCursor
        {
            Sort = "name",
            IsBefore = false,
            SortValue = "a",
            RowId = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            FirstItemIndex = 2,
            TotalCount = 5,
            Filter = filter,
        };
    }
}
