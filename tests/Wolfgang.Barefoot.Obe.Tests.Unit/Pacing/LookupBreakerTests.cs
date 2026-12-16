using Wolfgang.Barefoot.Obe.Pacing;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Pacing;

/// <summary>
/// The run stops when lookups keep failing in a row (DESIGN §5; Barefoot#86).
/// </summary>
public sealed class LookupBreakerTests
{
    [Fact]
    public void IsTripped_when_nothing_has_failed_is_false()
    {
        var breaker = new LookupBreaker(3);

        Assert.False(breaker.IsTripped);
        Assert.Equal(0, breaker.FailuresInARow);
    }



    [Fact]
    public void IsTripped_when_one_failure_short_of_the_limit_is_false()
    {
        var breaker = Failed(new LookupBreaker(3), times: 2);

        Assert.False(breaker.IsTripped);
        Assert.Equal(2, breaker.FailuresInARow);
    }



    [Fact]
    public void IsTripped_when_the_limit_is_reached_is_true()
    {
        var breaker = Failed(new LookupBreaker(3), times: 3);

        Assert.True(breaker.IsTripped);
    }



    [Fact]
    public void IsTripped_when_the_limit_is_one_trips_on_the_first_failure()
    {
        var breaker = new LookupBreaker(1);

        breaker.LookupFailed();

        Assert.True(breaker.IsTripped);
    }



    [Fact]
    public void LookupSucceeded_when_lookups_had_failed_starts_the_count_again()
    {
        var breaker = Failed(new LookupBreaker(3), times: 2);

        breaker.LookupSucceeded();
        breaker.LookupFailed();
        breaker.LookupFailed();

        Assert.False(breaker.IsTripped);
        Assert.Equal(2, breaker.FailuresInARow);
    }



    [Fact]
    public void LookupSucceeded_when_the_breaker_has_tripped_leaves_it_tripped()
    {
        var breaker = Failed(new LookupBreaker(2), times: 2);

        breaker.LookupSucceeded();

        Assert.True(breaker.IsTripped);
        Assert.Equal(2, breaker.FailuresInARow);
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_when_the_limit_is_below_one_throws(int failuresToTrip)
    {
        Assert.Throws<ArgumentOutOfRangeException>("failuresToTrip", () => new LookupBreaker(failuresToTrip));
    }



    private static LookupBreaker Failed(LookupBreaker breaker, int times)
    {
        for (var i = 0; i < times; i++)
        {
            breaker.LookupFailed();
        }

        return breaker;
    }
}
