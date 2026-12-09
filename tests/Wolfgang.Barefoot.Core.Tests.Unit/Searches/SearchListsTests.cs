using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Searches;

/// <summary>
/// The list of searches is ordered by name only, A to Z unless the caller asks otherwise
/// (Barefoot#73; ADR 0012 §5).
/// </summary>
public sealed class SearchListsTests
{
    [Fact]
    public void Name_when_read_is_the_name_field()
    {
        Assert.Equal("name", SearchLists.Name);
    }



    [Fact]
    public void Fields_when_read_holds_only_the_name_field()
    {
        Assert.Equal
        (
            ["name"],
            SearchLists.Fields
        );
    }



    [Fact]
    public void ByName_when_read_orders_by_name_from_A_to_Z()
    {
        Assert.Equal
        (
            new PageSort("name", IsDescending: false),
            SearchLists.ByName
        );
    }



    [Fact]
    public void ByName_when_resolved_for_a_request_that_names_no_order_is_the_order_used()
    {
        Assert.True(PageQuery.TryResolve(new PageRequest(), SearchLists.Fields, SearchLists.ByName, out var query));

        Assert.Equal
        (
            SearchLists.ByName,
            query.Sort
        );
    }
}
