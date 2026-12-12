using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

public sealed class ReferenceErrorsResortNotFoundTests
{
    [Fact]
    public void ResortNotFound_when_formatted_is_a_404_error_that_names_the_resort()
    {
        Assert.Equal("resort.not_found", ReferenceErrors.ResortNotFound.Name);
        Assert.Equal(404, ReferenceErrors.ResortNotFound.Status);
        Assert.Equal(ErrorSeverity.Error, ReferenceErrors.ResortNotFound.Severity);
        Assert.Equal("There is no resort 7.", ReferenceErrors.ResortNotFound.Format(7));
    }
}
