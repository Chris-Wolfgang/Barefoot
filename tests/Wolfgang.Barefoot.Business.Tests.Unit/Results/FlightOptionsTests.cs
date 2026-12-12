using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// A stored round trip as the Results screen shows it: stops, the time each way takes and the wait
/// between flights (DESIGN §6 and §7; Barefoot#97).
/// </summary>
public sealed class FlightOptionsTests
{
    private const string Eastern = "America/New_York";

    private const string Jamaica = "America/Jamaica";

    private static readonly DateOnly Day = new(2027, 1, 9);

    private static readonly Guid OptionId = Guid.Parse("90000000-0000-4000-8000-000000000001");



    [Fact]
    public void DurationOf_when_both_ends_have_a_zone_gives_the_minutes_between_them()
    {
        Assert.Equal(215, FlightOptions.DurationOf([Leg("AAA", Eastern, "GGG", Jamaica, new TimeOnly(8, 0), new TimeOnly(11, 35))]));
    }



    [Fact]
    public void DurationOf_when_the_zones_differ_takes_the_difference_out()
    {
        Assert.Equal(155, FlightOptions.DurationOf([Leg("AAA", Eastern, "LLL", "America/Chicago", new TimeOnly(8, 0), new TimeOnly(9, 35))]));
    }



    [Theory]
    [InlineData(null, Jamaica)]
    [InlineData(Eastern, null)]
    public void DurationOf_when_an_end_has_no_zone_gives_nothing(string? departureZone, string? arrivalZone)
    {
        Assert.Null(FlightOptions.DurationOf([Leg("AAA", departureZone, "GGG", arrivalZone, new TimeOnly(8, 0), new TimeOnly(11, 35))]));
    }



    [Fact]
    public void DurationOf_when_there_are_no_flights_gives_nothing()
    {
        Assert.Null(FlightOptions.DurationOf([]));
    }



    [Fact]
    public void LayoverOf_when_the_next_flight_leaves_from_the_same_airport_gives_the_wait()
    {
        var landed = Leg("AAA", Eastern, "MMM", zoneTo: null, new TimeOnly(6, 0), new TimeOnly(8, 10));
        var next = Leg("MMM", zoneFrom: null, "GGG", Jamaica, new TimeOnly(10, 0), new TimeOnly(13, 30));

        Assert.Equal(110, FlightOptions.LayoverOf(landed, next));
    }



    [Fact]
    public void LayoverOf_when_the_first_flight_lands_the_next_day_counts_from_then()
    {
        var landed = Leg("GGG", Jamaica, "MMM", zoneTo: null, new TimeOnly(22, 0), new TimeOnly(1, 30)) with { IsOvernight = true };
        var next = Leg("MMM", zoneFrom: null, "AAA", Eastern, new TimeOnly(6, 0), new TimeOnly(9, 0)) with { DepartureDate = Day.AddDays(1) };

        Assert.Equal(270, FlightOptions.LayoverOf(landed, next));
    }



    [Fact]
    public void LayoverOf_when_the_clocks_go_forward_during_the_wait_takes_the_hour_out()
    {
        var sunday = new DateOnly(2027, 3, 14);
        var landed = Leg("LLL", zoneFrom: null, "AAA", Eastern, new TimeOnly(0, 0), new TimeOnly(1, 30)) with { DepartureDate = sunday };
        var next = Leg("AAA", Eastern, "GGG", Jamaica, new TimeOnly(3, 30), new TimeOnly(6, 0)) with { DepartureDate = sunday };

        Assert.Equal(60, FlightOptions.LayoverOf(landed, next));
    }



    [Fact]
    public void LayoverOf_when_the_next_flight_leaves_from_another_airport_or_before_the_landing_gives_nothing()
    {
        var landed = Leg("AAA", Eastern, "MMM", zoneTo: null, new TimeOnly(6, 0), new TimeOnly(8, 10));

        Assert.Null(FlightOptions.LayoverOf(landed, Leg("NNN", zoneFrom: null, "GGG", Jamaica, new TimeOnly(10, 0), new TimeOnly(13, 30))));
        Assert.Null(FlightOptions.LayoverOf(landed, Leg("MMM", zoneFrom: null, "GGG", Jamaica, new TimeOnly(8, 0), new TimeOnly(11, 30))));
        Assert.Equal(0, FlightOptions.LayoverOf(landed, Leg("MMM", zoneFrom: null, "GGG", Jamaica, new TimeOnly(8, 10), new TimeOnly(11, 30))));
    }



    [Fact]
    public void ResponseOf_when_the_way_out_has_a_stop_gives_its_flights_stops_wait_and_time()
    {
        var option = new StoredFlightOption
        (
            OptionId,
            1224.50m,
            new StoredFlightDirection
            (
                [
                    Flight(Leg("AAA", Eastern, "MMM", zoneTo: null, new TimeOnly(6, 0), new TimeOnly(8, 10)), "EX100"),
                    Flight(Leg("MMM", zoneFrom: null, "GGG", Jamaica, new TimeOnly(10, 0), new TimeOnly(13, 30)), "EX200"),
                ],
                IsOvernight: false
            ),
            new StoredFlightDirection([], IsOvernight: true)
        );

        var answered = FlightOptions.ResponseOf(option);

        Assert.Equal(OptionId, answered.Id);
        Assert.Equal(1224.50m, answered.FareAmount);
        Assert.Equal
        (
            [
                new FlightLegResponse("Example Air", "EX100", "Example Regional", "Main Cabin", Day, new TimeOnly(6, 0), "AAA", new TimeOnly(8, 10), "MMM", IsOvernight: false, LayoverMinutes: 110),
                new FlightLegResponse("Example Air", "EX200", "Example Regional", "Main Cabin", Day, new TimeOnly(10, 0), "MMM", new TimeOnly(13, 30), "GGG", IsOvernight: false, LayoverMinutes: null),
            ],
            answered.Outbound.Legs
        );
        Assert.Equal(1, answered.Outbound.StopCount);
        Assert.Equal(450, answered.Outbound.DurationMinutes);
        Assert.False(answered.Outbound.IsOvernight);
    }



    [Fact]
    public void ResponseOf_when_a_way_has_no_flights_gives_no_stops_and_no_time()
    {
        var option = new StoredFlightOption
        (
            OptionId,
            999m,
            new StoredFlightDirection([Flight(Leg("AAA", Eastern, "GGG", Jamaica, new TimeOnly(8, 0), new TimeOnly(11, 35)), "EX300")], IsOvernight: false),
            new StoredFlightDirection([], IsOvernight: true)
        );

        var answered = FlightOptions.ResponseOf(option);

        Assert.Empty(answered.Return.Legs);
        Assert.Equal(0, answered.Return.StopCount);
        Assert.Null(answered.Return.DurationMinutes);
        Assert.True(answered.Return.IsOvernight);
        Assert.Equal(0, answered.Outbound.StopCount);
        Assert.Null(Assert.Single(answered.Outbound.Legs).LayoverMinutes);
    }



    [Fact]
    public void Methods_when_given_nothing_throw()
    {
        var leg = Leg("AAA", Eastern, "GGG", Jamaica, new TimeOnly(8, 0), new TimeOnly(11, 35));

        Assert.Throws<ArgumentNullException>("option", () => FlightOptions.ResponseOf(null!));
        Assert.Throws<ArgumentNullException>("legs", () => FlightOptions.DurationOf(null!));
        Assert.Throws<ArgumentNullException>("landed", () => FlightOptions.LayoverOf(null!, leg));
        Assert.Throws<ArgumentNullException>("next", () => FlightOptions.LayoverOf(leg, null!));
    }



    private static StoredFlightLeg Flight(FoundLeg times, string number)
    {
        return new StoredFlightLeg(times, "Example Air", number, "Example Regional", "Main Cabin");
    }



    private static FoundLeg Leg
    (
        string from,
        string? zoneFrom,
        string to,
        string? zoneTo,
        TimeOnly departs,
        TimeOnly arrives
    )
    {
        return new FoundLeg(Day, departs, from, zoneFrom, arrives, to, zoneTo, IsOvernight: false);
    }
}
