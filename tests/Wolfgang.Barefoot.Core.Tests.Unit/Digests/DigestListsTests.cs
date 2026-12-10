using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Digests;

/// <summary>
/// The lists of digests are ordered by when each digest was stored, newest first unless the caller
/// asks otherwise (ADR 0006 §5; ADR 0012 §5).
/// </summary>
public sealed class DigestListsTests
{
    private static readonly DateTimeOffset Stored = new(2026, 11, 4, 6, 40, 0, 123, TimeSpan.Zero);



    [Fact]
    public void Fields_when_read_holds_only_the_created_field()
    {
        Assert.Equal("created", DigestLists.Created);
        Assert.Equal(["created"], DigestLists.Fields);
    }



    [Fact]
    public void NewestFirst_when_read_orders_by_created_from_the_newest()
    {
        Assert.Equal
        (
            new PageSort("created", IsDescending: true),
            DigestLists.NewestFirst
        );
    }



    [Fact]
    public void SortValueOf_when_the_instant_has_an_offset_writes_it_in_UTC_and_reads_back_the_same_instant()
    {
        var local = Stored
            .AddTicks(4567)
            .ToOffset(TimeSpan.FromHours(-5));

        var text = DigestLists.SortValueOf(local);

        Assert.Equal("2026-11-04T06:40:00.1234567+00:00", text);
        Assert.True(DigestLists.TryReadSortValue(text, out var read));
        Assert.Equal(local, read);
        Assert.Equal(TimeSpan.Zero, read.Offset);
    }



    [Theory]
    [InlineData("")]
    [InlineData("yesterday")]
    [InlineData("2026-11-04")]
    public void TryReadSortValue_when_the_text_is_not_an_instant_says_so(string text)
    {
        Assert.False(DigestLists.TryReadSortValue(text, out _));
    }



    [Fact]
    public void TryResolve_when_nothing_is_asked_gives_the_first_page_newest_first()
    {
        Assert.True(DigestLists.TryResolve(new PageRequest(), out var query));
        Assert.Equal(new PageQuery(DigestLists.NewestFirst, PageSize.Default, Cursor: null), query);
    }



    [Fact]
    public void TryResolve_when_the_cursor_carries_an_instant_keeps_it()
    {
        var cursor = Cursor(DigestLists.SortValueOf(Stored));

        Assert.True(DigestLists.TryResolve(new PageRequest(After: cursor.Encode()), out var query));
        Assert.Equal(cursor, query.Cursor);
    }



    [Fact]
    public void TryResolve_when_the_request_is_malformed_refuses_it()
    {
        Assert.False(DigestLists.TryResolve(new PageRequest(Sort: "subject"), out var unknownSort));
        Assert.Null(unknownSort);
        Assert.False(DigestLists.TryResolve(new PageRequest(After: Cursor("yesterday").Encode()), out var noInstant));
        Assert.Null(noInstant);
    }



    private static PageCursor Cursor(string sortValue)
    {
        return new PageCursor
        {
            Sort = DigestLists.NewestFirst.Text,
            IsBefore = false,
            SortValue = sortValue,
            RowId = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f"),
            FirstItemIndex = 25,
            TotalCount = 60,
        };
    }
}
