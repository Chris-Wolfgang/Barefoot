using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageSortTests
{
    private static readonly string[] Fields = ["createdUtc", "subject"];

    private static readonly PageSort Newest = new("createdUtc", IsDescending: true);



    [Theory]
    [InlineData("subject", "subject", false)]
    [InlineData("-subject", "subject", true)]
    [InlineData("createdUtc", "createdUtc", false)]
    [InlineData(" -createdUtc ", "createdUtc", true)]
    public void TryParse_when_the_field_is_one_of_the_list_gives_it_and_its_direction(string text, string field, bool isDescending)
    {
        Assert.True(PageSort.TryParse(text, Fields, Newest, out var sort));
        Assert.Equal(new PageSort(field, isDescending), sort);
    }



    [Fact]
    public void TryParse_when_the_field_is_spelled_in_another_case_gives_the_spelling_of_the_list()
    {
        Assert.True(PageSort.TryParse("-CREATEDUTC", Fields, Newest, out var sort));
        Assert.Equal("createdUtc", sort.Field);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryParse_when_nothing_is_asked_for_gives_the_order_of_the_list(string? text)
    {
        Assert.True(PageSort.TryParse(text, Fields, Newest, out var sort));
        Assert.Same(Newest, sort);
    }



    [Theory]
    [InlineData("price")]
    [InlineData("-")]
    [InlineData("--subject")]
    [InlineData("subject,createdUtc")]
    public void TryParse_when_the_field_is_not_one_of_the_list_refuses(string text)
    {
        Assert.False(PageSort.TryParse(text, Fields, Newest, out var sort));
        Assert.Null(sort);
    }



    [Fact]
    public void Text_when_read_is_the_field_with_a_minus_for_descending()
    {
        Assert.Equal("-createdUtc", Newest.Text);
        Assert.Equal("subject", new PageSort("subject", IsDescending: false).Text);
    }



    [Fact]
    public void TryParse_when_a_part_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("fields", () => PageSort.TryParse("subject", null!, Newest, out _));
        Assert.Throws<ArgumentNullException>("fallback", () => PageSort.TryParse("subject", Fields, null!, out _));
    }
}
