using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageQueryTests
{
    private static readonly string[] Fields = ["code", "name"];

    private static readonly PageSort ByCode = new("code", IsDescending: false);



    [Fact]
    public void TryResolve_when_nothing_is_asked_for_gives_the_first_page_in_the_order_of_the_list()
    {
        Assert.True(PageQuery.TryResolve(new PageRequest(), Fields, ByCode, out var query));
        Assert.Equal(new PageQuery(ByCode, PageSize.Default, Cursor: null), query);
    }



    [Fact]
    public void TryResolve_when_a_sort_and_a_size_are_asked_for_gives_them()
    {
        Assert.True(PageQuery.TryResolve(new PageRequest(Sort: "-name", Size: 50), Fields, ByCode, out var query));
        Assert.Equal(new PageSort("name", IsDescending: true), query.Sort);
        Assert.Equal(50, query.Size);
        Assert.Null(query.Cursor);
    }



    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryResolve_when_a_cursor_is_sent_the_way_it_points_gives_it(bool isBefore)
    {
        var cursor = Cursor("code", isBefore);
        var request = isBefore
            ? new PageRequest(Before: cursor.Encode())
            : new PageRequest(After: cursor.Encode());

        Assert.True(PageQuery.TryResolve(request, Fields, ByCode, out var query));
        Assert.Equal(cursor, query.Cursor);
    }



    [Fact]
    public void TryResolve_when_a_cursor_is_sent_the_wrong_way_round_refuses()
    {
        Assert.False(PageQuery.TryResolve(new PageRequest(Before: Cursor("code", isBefore: false).Encode()), Fields, ByCode, out _));
        Assert.False(PageQuery.TryResolve(new PageRequest(After: Cursor("code", isBefore: true).Encode()), Fields, ByCode, out _));
    }



    [Fact]
    public void TryResolve_when_the_cursor_was_issued_under_another_sort_refuses()
    {
        var underName = Cursor("name", isBefore: false).Encode();
        var descending = Cursor("-code", isBefore: false).Encode();

        Assert.False(PageQuery.TryResolve(new PageRequest(After: underName), Fields, ByCode, out _));
        Assert.False(PageQuery.TryResolve(new PageRequest(After: descending, Sort: "code"), Fields, ByCode, out _));
        Assert.True(PageQuery.TryResolve(new PageRequest(After: underName, Sort: "name"), Fields, ByCode, out _));
    }



    [Fact]
    public void TryResolve_when_both_cursors_are_sent_refuses()
    {
        var request = new PageRequest(After: Cursor("code", isBefore: false).Encode(), Before: Cursor("code", isBefore: true).Encode());

        Assert.False(PageQuery.TryResolve(request, Fields, ByCode, out var query));
        Assert.Null(query);
    }



    [Theory]
    [InlineData("not a cursor!", null, null)]
    [InlineData(null, "price", null)]
    [InlineData(null, null, 0)]
    public void TryResolve_when_a_part_is_malformed_refuses(string? after, string? sort, int? size)
    {
        Assert.False(PageQuery.TryResolve(new PageRequest(After: after, Sort: sort, Size: size), Fields, ByCode, out var query));
        Assert.Null(query);
    }



    [Fact]
    public void TryResolve_when_the_request_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("request", () => PageQuery.TryResolve(null!, Fields, ByCode, out _));
    }



    private static PageCursor Cursor(string sort, bool isBefore)
    {
        return new PageCursor
        {
            Sort = sort,
            IsBefore = isBefore,
            SortValue = "AAA",
            RowId = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f"),
            FirstItemIndex = 25,
            TotalCount = 62,
        };
    }
}
