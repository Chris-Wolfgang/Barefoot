using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Paging;

public sealed class PageErrorsTests
{
    [Fact]
    public void Malformed_when_read_is_the_400_of_ADR_0012()
    {
        Assert.Equal("page.malformed", PageErrors.Malformed.Name);
        Assert.Equal(400, PageErrors.Malformed.Status);
        Assert.Equal
        (
            "The page that was asked for is not valid. Check the cursor, the sort and the size.",
            PageErrors.Malformed.Format()
        );
    }
}
