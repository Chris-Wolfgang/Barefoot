using System.Buffers.Text;
using System.Text;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageCursorTests
{
    private static readonly PageCursor Cursor = new()
    {
        Sort = "-createdUtc",
        IsBefore = false,
        SortValue = "2026-11-04T06:40:00.0000000+00:00",
        RowId = Guid.Parse("7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f"),
        FirstItemIndex = 25,
        TotalCount = 62,
    };



    [Fact]
    public void TryDecode_when_given_what_Encode_wrote_gives_the_same_cursor()
    {
        Assert.True(PageCursor.TryDecode(Cursor.Encode(), out var read));
        Assert.Equal(Cursor, read);
    }



    [Fact]
    public void TryDecode_when_the_cursor_points_backwards_keeps_that()
    {
        var before = Cursor with { IsBefore = true, FirstItemIndex = 0, SortValue = "Winter week · \"quoted\"" };

        Assert.True(PageCursor.TryDecode(before.Encode(), out var read));
        Assert.Equal(before, read);
    }



    [Fact]
    public void Encode_when_called_gives_text_that_is_safe_in_a_query_string()
    {
        Assert.Matches("^[A-Za-z0-9_-]+$", Cursor.Encode());
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a cursor!")]
    [InlineData("AAAA")]
    public void TryDecode_when_the_text_is_not_a_cursor_refuses(string? text)
    {
        Assert.False(PageCursor.TryDecode(text, out var read));
        Assert.Null(read);
    }



    [Theory]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("{\"S\":null,\"B\":false,\"V\":\"x\",\"R\":\"7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f\",\"I\":0,\"N\":1}")]
    [InlineData("{\"S\":\"subject\",\"B\":false,\"V\":null,\"R\":\"7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f\",\"I\":0,\"N\":1}")]
    [InlineData("{\"S\":\"subject\",\"B\":false,\"V\":\"x\",\"R\":\"7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f\",\"I\":-1,\"N\":1}")]
    [InlineData("{\"S\":\"subject\",\"B\":false,\"V\":\"x\",\"R\":\"7b8293a4-b5c6-4d7e-a8f9-0a1b2c3d4e5f\",\"I\":0,\"N\":-1}")]
    [InlineData("{\"S\":\"subject\",\"B\":false,\"V\":\"x\",\"R\":\"not an id\",\"I\":0,\"N\":1}")]
    public void TryDecode_when_the_text_decodes_to_something_else_refuses(string json)
    {
        var text = Base64Url.EncodeToString(Encoding.UTF8.GetBytes(json));

        Assert.False(PageCursor.TryDecode(text, out var read));
        Assert.Null(read);
    }
}
