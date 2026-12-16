using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

/// <summary>
/// A filter that is not set still counts as a part of the fingerprint, so a cursor issued with no
/// filters is refused under a list that has one unset filter (ADR 0012 §5).
/// </summary>
public sealed class PageFilterMissingPartTests
{
    [Fact]
    public void Of_when_one_part_is_not_set_differs_from_no_parts()
    {
        Assert.NotEqual(PageFilter.Of(), PageFilter.Of((string?)null));
    }



    [Fact]
    public void Of_when_a_part_is_not_set_differs_from_leaving_it_out()
    {
        Assert.NotEqual(PageFilter.Of("a"), PageFilter.Of(null, "a"));
    }
}
