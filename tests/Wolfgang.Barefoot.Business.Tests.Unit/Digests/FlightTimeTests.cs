using Wolfgang.Barefoot.Business.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A direction's flight time runs from its first departure to its last arrival, layovers included,
/// and is corrected for time zones only when both end airports have one (DESIGN §4 and §7).
/// </summary>
public sealed class FlightTimeTests
{
    private const string Eastern = "America/New_York";
    private const string Central = "America/Chicago";

    private static readonly DateOnly Day = new(2027, 2, 10);



    private static LegTimes Leg
    (
        string departs,
        string arrives,
        string? from = null,
        string? to = null,
        bool overnight = false,
        int dayOffset = 0
    )
    {
        return new LegTimes
        (
            Day.AddDays(dayOffset),
            TimeOnly.Parse(departs, System.Globalization.CultureInfo.InvariantCulture),
            from,
            TimeOnly.Parse(arrives, System.Globalization.CultureInfo.InvariantCulture),
            to,
            overnight
        );
    }



    [Fact]
    public void MinutesOf_when_the_direction_is_one_flight_is_departure_to_arrival()
    {
        Assert.Equal(215, FlightTime.MinutesOf([Leg("08:00", "11:35")]));
    }



    [Fact]
    public void MinutesOf_when_the_direction_has_a_layover_counts_the_layover()
    {
        var minutes = FlightTime.MinutesOf([Leg("06:00", "08:10"), Leg("10:00", "13:30")]);

        Assert.Equal(450, minutes);
    }



    [Fact]
    public void MinutesOf_when_the_last_flight_is_overnight_lands_the_next_day()
    {
        var minutes = FlightTime.MinutesOf([Leg("22:00", "01:30", overnight: true)]);

        Assert.Equal(210, minutes);
    }



    [Fact]
    public void MinutesOf_when_a_later_flight_leaves_the_next_day_counts_from_the_first_departure()
    {
        var minutes = FlightTime.MinutesOf([Leg("21:00", "23:00"), Leg("06:00", "09:00", dayOffset: 1)]);

        Assert.Equal(720, minutes);
    }



    [Fact]
    public void MinutesOf_when_both_end_airports_have_a_zone_takes_the_zone_difference_out()
    {
        var west = FlightTime.MinutesOf([Leg("08:00", "09:30", Eastern, Central)]);
        var east = FlightTime.MinutesOf([Leg("08:00", "11:30", Central, Eastern)]);

        Assert.Equal(150, west);
        Assert.Equal(150, east);
    }



    [Fact]
    public void MinutesOf_when_the_zones_are_those_of_the_end_airports_ignores_the_zone_of_a_stop()
    {
        var minutes = FlightTime.MinutesOf
        (
            [
                Leg("08:00", "09:00", Eastern, Central),
                Leg("10:00", "13:00", Central, Eastern),
            ]
        );

        Assert.Equal(300, minutes);
    }



    [Theory]
    [InlineData(Eastern, null)]
    [InlineData(null, Central)]
    [InlineData(Eastern, "Nowhere/Unknown")]
    public void MinutesOf_when_an_end_airport_has_no_usable_zone_uses_the_times_as_given(string? from, string? to)
    {
        Assert.Equal(90, FlightTime.MinutesOf([Leg("08:00", "09:30", from, to)]));
    }



    [Theory]
    [InlineData("08:00", "08:00")]
    [InlineData("08:00", "07:15")]
    public void MinutesOf_when_the_trip_does_not_end_after_it_starts_is_not_known(string departs, string arrives)
    {
        Assert.Null(FlightTime.MinutesOf([Leg(departs, arrives)]));
    }



    [Fact]
    public void MinutesOf_when_the_direction_has_no_flights_throws()
    {
        Assert.Throws<ArgumentException>("legs", () => FlightTime.MinutesOf([]));
        Assert.Throws<ArgumentNullException>("legs", () => FlightTime.MinutesOf(null!));
    }



    [Theory]
    [InlineData(300, 300, 300, true)]
    [InlineData(301, 200, 300, false)]
    [InlineData(200, 301, 300, false)]
    [InlineData(900, 900, null, true)]
    [InlineData(null, 300, 300, true)]
    [InlineData(300, null, 300, true)]
    [InlineData(null, 301, 300, false)]
    public void IsWithin_when_given_a_limit_passes_only_a_round_trip_with_neither_direction_over_it
    (
        int? outbound,
        int? back,
        int? most,
        bool expected
    )
    {
        Assert.Equal(expected, FlightTime.IsWithin(outbound, back, most));
    }



    [Fact]
    public void LegTimes_when_built_keeps_what_the_site_gave()
    {
        var leg = Leg("08:00", "09:30", Eastern, Central, overnight: true);

        Assert.Equal(Day, leg.DepartureDate);
        Assert.Equal(new TimeOnly(8, 0), leg.DepartureTime);
        Assert.Equal(Eastern, leg.DepartureTimeZoneId);
        Assert.Equal(new TimeOnly(9, 30), leg.ArrivalTime);
        Assert.Equal(Central, leg.ArrivalTimeZoneId);
        Assert.True(leg.IsOvernight);
    }
}
