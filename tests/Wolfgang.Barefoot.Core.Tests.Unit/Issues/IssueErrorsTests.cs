using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Issues;

public sealed class IssueErrorsTests
{
    [Fact]
    public void NotFound_when_formatted_is_a_404_error_that_names_the_issue()
    {
        Assert.Equal("issue.not_found", IssueErrors.NotFound.Name);
        Assert.Equal(404, IssueErrors.NotFound.Status);
        Assert.Equal(ErrorSeverity.Error, IssueErrors.NotFound.Severity);
        Assert.Equal("There is no open issue 7.", IssueErrors.NotFound.Format(7));
    }
}
