using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Pacing;

/// <summary>
/// A pacer refuses a negative delay or jitter and says which values it takes (Barefoot#86).
/// </summary>
public sealed class LookupPacerRangeTests
{
    [Fact]
    public void Constructor_when_a_value_is_negative_says_the_values_are_zero_or_more()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>
        (
            "settings",
            () => new LookupPacer(new WorkerSettings(PolitenessDelayMs: -1, PolitenessJitterMs: 0), TestClock.Create())
        );

        Assert.StartsWith("The politeness delay and jitter are 0 or more milliseconds.", thrown.Message, StringComparison.Ordinal);
    }
}
