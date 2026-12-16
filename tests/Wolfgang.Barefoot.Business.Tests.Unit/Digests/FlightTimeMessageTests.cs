using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A direction with no flights is refused with a sentence that says what a direction needs.
/// </summary>
public sealed class FlightTimeMessageTests
{
    [Fact]
    public void MinutesOf_when_the_direction_has_no_flights_says_it_needs_one()
    {
        var thrown = Assert.Throws<ArgumentException>("legs", () => FlightTime.MinutesOf([]));

        Assert.StartsWith("A direction has at least one flight.", thrown.Message, StringComparison.Ordinal);
    }
}
