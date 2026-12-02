using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Users;

public sealed class UserErrorsTests
{
    [Fact]
    public void NotFound_when_formatted_is_a_404_that_names_the_id()
    {
        var id = Guid.Parse("40000000-0000-4000-8000-000000000002");

        Assert.Equal("user.not_found", UserErrors.NotFound.Name);
        Assert.Equal(404, UserErrors.NotFound.Status);
        Assert.Equal(ErrorSeverity.Error, UserErrors.NotFound.Severity);
        Assert.Equal("There is no person 40000000-0000-4000-8000-000000000002.", UserErrors.NotFound.Format(id));
    }



    [Fact]
    public void CurrentVersion_when_read_is_the_first_version_of_the_terms()
    {
        Assert.Equal(1, Terms.CurrentVersion);
    }
}
