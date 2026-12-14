using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageFilterTests
{
    private static readonly string[] Fields = ["name"];

    private static readonly PageSort ByName = new("name", IsDescending: false);



    [Fact]
    public void The_same_filters_give_the_same_fingerprint()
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
    public void Different_filters_give_different_fingerprints(string? first1, string? first2, string? second1, string? second2)
    {
        Assert.NotEqual
        (
            PageFilter.Of(first1, first2),
            PageFilter.Of(second1, second2)
        );
    }



    [Fact]
    public void A_fingerprint_is_short_text_a_url_can_carry()
    {
        var fingerprint = PageFilter.Of(new string('x', 500));

        Assert.Matches("^[A-Za-z0-9_-]{16}$", fingerprint);
    }



    [Fact]
    public void A_list_narrowed_by_filters_never_has_the_fingerprint_of_one_that_nothing_narrows()
    {
        Assert.NotEqual(PageFilter.None, PageFilter.Of());
        Assert.NotEqual(PageFilter.None, PageFilter.Of(null));
    }



    [Fact]
    public void A_cursor_carries_its_filters_through_its_text()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.True(PageCursor.TryDecode(cursor.Encode(), out var read));
        Assert.Equal(cursor, read);
    }



    [Fact]
    public void A_cursor_written_without_filters_reads_as_a_list_that_nothing_narrows()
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
    public void TryResolve_gives_the_filters_to_the_query()
    {
        var filter = PageFilter.Of("pat");

        Assert.True(PageQuery.TryResolve(new PageRequest(), Fields, ByName, filter, out var query));
        Assert.Equal(filter, query.Filter);
    }



    [Fact]
    public void TryResolve_accepts_a_cursor_issued_under_the_same_filters()
    {
        var filter = PageFilter.Of("pat");
        var cursor = Cursor(filter);

        Assert.True(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, filter, out var query));
        Assert.Equal(cursor, query.Cursor);
    }



    [Fact]
    public void TryResolve_refuses_a_cursor_issued_under_other_filters()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, PageFilter.Of("sam"), out _));
    }



    [Fact]
    public void TryResolve_of_a_list_that_nothing_narrows_refuses_a_cursor_issued_under_filters()
    {
        var cursor = Cursor(PageFilter.Of("pat"));

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, out _));
    }



    [Fact]
    public void TryResolve_of_a_narrowed_list_refuses_a_cursor_issued_without_filters()
    {
        var cursor = Cursor(PageFilter.None);

        Assert.False(PageQuery.TryResolve(new PageRequest(After: cursor.Encode()), Fields, ByName, PageFilter.Of("pat"), out _));
    }



    [Fact]
    public void TryResolve_refuses_a_missing_fingerprint()
    {
        Assert.Throws<ArgumentNullException>
        (
            () => PageQuery.TryResolve(new PageRequest(), Fields, ByName, filter: null!, out _)
        );
    }



    [Fact]
    public void The_cursors_of_a_page_carry_the_filters_of_its_query()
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
