using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

/// <summary>
/// A list of reference data is ordered by code, A to Z, when the caller names no order.
/// </summary>
public sealed class ReferenceListsTests
{
    [Fact]
    public void ByCode_when_read_orders_by_code_from_A_to_Z()
    {
        Assert.Equal("code", ReferenceLists.ByCode.Field);
        Assert.False(ReferenceLists.ByCode.IsDescending);
        Assert.Equal("code", ReferenceLists.ByCode.Text);
    }
}
