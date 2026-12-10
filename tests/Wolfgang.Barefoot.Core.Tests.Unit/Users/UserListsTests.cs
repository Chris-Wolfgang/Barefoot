using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Users;

/// <summary>
/// The list of people is ordered by name only, A to Z unless the caller asks otherwise (ADR 0012 §5).
/// </summary>
public sealed class UserListsTests
{
    [Fact]
    public void Name_when_read_is_the_name_field()
    {
        Assert.Equal("name", UserLists.Name);
    }



    [Fact]
    public void Fields_when_read_holds_only_the_name_field()
    {
        Assert.Equal
        (
            ["name"],
            UserLists.Fields
        );
    }



    [Fact]
    public void ByName_when_read_orders_by_name_from_A_to_Z()
    {
        Assert.Equal
        (
            new PageSort("name", IsDescending: false),
            UserLists.ByName
        );
    }
}
