using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Versioning;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Versioning;

/// <summary>
/// Asking for the message of a version check that has not run is refused with a sentence that says
/// so (ADR 0010 §8).
/// </summary>
public sealed class VersionCheckMessageTests
{
    [Fact]
    public void MessageFor_when_the_check_has_not_run_says_so()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>(() => VersionCheck.MessageFor(VersionCompatibility.NotSet));

        Assert.StartsWith("The version check has not run.", thrown.Message, StringComparison.Ordinal);
    }
}
