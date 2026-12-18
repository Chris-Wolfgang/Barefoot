using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The cost of a work list already built, as a search preview counts it (Barefoot#69).
/// </summary>
public sealed class SearchCostExpansionTests
{
    [Fact]
    public void OfExpansion_when_the_work_list_is_empty_counts_nothing()
    {
        Assert.Equal(new SearchCost(0, 0, 0, 0, 0), SearchCost.OfExpansion(new Expansion([], [], [])));
    }



    [Fact]
    public void OfExpansion_when_given_no_work_list_throws()
    {
        Assert.Throws<ArgumentNullException>("expansion", () => SearchCost.OfExpansion(null!));
    }
}
