using System.Globalization;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Core.Tests.Unit.SystemStatus;

/// <summary>
/// <see cref="FreeAllowance"/>: when a used-up allowance comes back, and the one sentence every
/// headless tool prints for it (ADR 0001 §3, issue #125).
/// </summary>
public sealed class FreeAllowanceTests
{
    [Theory]
    [InlineData("2026-11-28T10:15:00+00:00", "2026-12-01T00:00:00+00:00")]
    [InlineData("2026-12-31T23:59:59+00:00", "2027-01-01T00:00:00+00:00")]
    [InlineData("2026-02-01T00:00:00+00:00", "2026-03-01T00:00:00+00:00")]
    [InlineData("2026-03-31T22:00:00-05:00", "2026-05-01T00:00:00+00:00")]
    public void ResetsAtUtc_when_given_an_instant_is_midnight_UTC_on_the_first_of_the_next_month(string now, string expected)
    {
        var resets = FreeAllowance.ResetsAtUtc(DateTimeOffset.Parse(now, CultureInfo.InvariantCulture));

        Assert.Equal(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture), resets);
        Assert.Equal(TimeSpan.Zero, resets.Offset);
    }



    [Theory]
    [InlineData("2026-12-01T00:00:00+00:00", -5, "1 December 2026 00:00 UTC (7:00 PM 30 November, local time)")]
    [InlineData("2027-01-01T00:00:00+00:00", 1, "1 January 2027 00:00 UTC (1:00 AM 1 January, local time)")]
    [InlineData("2026-03-01T00:00:00+00:00", 0, "1 March 2026 00:00 UTC (12:00 AM 1 March, local time)")]
    [InlineData("2026-02-28T19:00:00-05:00", 0, "1 March 2026 00:00 UTC (12:00 AM 1 March, local time)")]
    public void UsedUp_when_given_the_reset_names_it_in_UTC_and_in_local_time(string resetsAt, int localOffsetHours, string expected)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(localOffsetHours), "test", "test");

        Assert.Equal
        (
            $"Monthly free database allowance used up. The database is paused until {expected}.",
            FreeAllowance.UsedUp(DateTimeOffset.Parse(resetsAt, CultureInfo.InvariantCulture), zone)
        );
    }



    [Fact]
    public void UsedUp_when_given_no_time_zone_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>(() => FreeAllowance.UsedUp(DateTimeOffset.UnixEpoch, null!));

        Assert.Equal("localTimeZone", thrown.ParamName);
    }
}
