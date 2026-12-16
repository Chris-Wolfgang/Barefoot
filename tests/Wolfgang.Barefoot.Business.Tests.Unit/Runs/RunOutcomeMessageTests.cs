using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A lookup status that no lookup is stored with is refused with a sentence that says so.
/// </summary>
public sealed class RunOutcomeMessageTests
{
    [Fact]
    public void IsDone_when_the_status_is_not_a_stored_one_says_so()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>("status", () => RunOutcome.IsDone((WorkStatus)99));

        Assert.StartsWith("The status is not one a lookup is stored with.", thrown.Message, StringComparison.Ordinal);
    }
}
