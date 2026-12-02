using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageSizeTests
{
    [Theory]
    [InlineData(null, 25)]
    [InlineData(1, 1)]
    [InlineData(25, 25)]
    [InlineData(200, 200)]
    [InlineData(201, 200)]
    [InlineData(int.MaxValue, 200)]
    public void TryResolve_when_the_request_is_none_or_at_least_one_gives_the_size_capped(int? requested, int expected)
    {
        Assert.True(PageSize.TryResolve(requested, out var size));
        Assert.Equal(expected, size);
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void TryResolve_when_less_than_one_row_is_asked_for_refuses(int requested)
    {
        Assert.False(PageSize.TryResolve(requested, out _));
    }



    [Fact]
    public void Default_when_read_is_25_and_the_cap_200_as_ADR_0012_says()
    {
        Assert.Equal(25, PageSize.Default);
        Assert.Equal(200, PageSize.Max);
    }
}
