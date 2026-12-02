using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class DigestDateTests
{
    private static readonly DateTimeOffset LateEvening = new(2026, 11, 4, 2, 30, 0, TimeSpan.Zero);



    [Fact]
    public void Of_when_the_reader_has_a_time_zone_gives_the_day_there()
    {
        Assert.Equal(new DateOnly(2026, 11, 3), DigestDate.Of(LateEvening, "America/New_York"));
        Assert.Equal(new DateOnly(2026, 11, 4), DigestDate.Of(LateEvening, "Europe/Berlin"));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("Nowhere/Unknown")]
    public void Of_when_the_reader_has_no_known_time_zone_gives_the_utc_day(string? timeZoneId)
    {
        Assert.Equal(new DateOnly(2026, 11, 4), DigestDate.Of(LateEvening, timeZoneId));
    }



    [Fact]
    public void Of_when_the_start_carries_an_offset_and_no_zone_is_known_still_gives_the_utc_day()
    {
        var sameInstant = new DateTimeOffset(2026, 11, 3, 21, 30, 0, TimeSpan.FromHours(-5));

        Assert.Equal(new DateOnly(2026, 11, 4), DigestDate.Of(sameInstant, timeZoneId: null));
    }
}
