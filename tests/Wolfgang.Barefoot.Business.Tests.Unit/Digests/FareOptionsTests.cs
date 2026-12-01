using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

public sealed class FareOptionsTests
{
    private static readonly Guid Stay = Guid.Parse("1a2b3c4d-5e6f-4a7b-8c9d-0e1f2a3b4c5d");

    private static readonly DateOnly Day = new(2027, 2, 15);



    [Fact]
    public void Of_when_there_is_no_limit_gives_every_round_trip_with_its_stops_counted()
    {
        var direct = Fare("AAA", 400m, [Leg(8, 0, 11, 0)], [Leg(14, 0, 17, 0)]);
        var oneStop = Fare("BBB", 350m, [Leg(6, 0, 8, 0), Leg(9, 0, 12, 0)], [Leg(13, 0, 18, 0)]);

        var options = FareOptions.Of([direct, oneStop], maxFlightMinutes: null);

        Assert.Equal
        (
            [new FareOption("AAA", 400m, 0, 0), new FareOption("BBB", 350m, 1, 0)],
            options
        );
    }



    [Theory]
    [InlineData(180, true)]
    [InlineData(179, false)]
    public void Of_when_the_way_out_is_at_or_over_the_limit_keeps_or_drops_the_round_trip(int limit, bool kept)
    {
        var fare = Fare("AAA", 400m, [Leg(8, 0, 11, 0)], [Leg(14, 0, 16, 0)]);

        Assert.Equal(kept, FareOptions.Of([fare], limit).Count == 1);
    }



    [Fact]
    public void Of_when_the_way_back_takes_longer_than_the_limit_drops_the_round_trip()
    {
        var fare = Fare("AAA", 400m, [Leg(8, 0, 10, 0)], [Leg(14, 0, 19, 0)]);

        Assert.Empty(FareOptions.Of([fare], maxFlightMinutes: 240));
    }



    [Fact]
    public void Of_when_a_direction_has_layovers_measures_from_the_first_departure_to_the_last_arrival()
    {
        var fare = Fare("AAA", 400m, [Leg(6, 0, 8, 0), Leg(11, 0, 13, 0)], [Leg(14, 0, 16, 0)]);

        Assert.Empty(FareOptions.Of([fare], maxFlightMinutes: 419));
        Assert.Single(FareOptions.Of([fare], maxFlightMinutes: 420));
    }



    [Fact]
    public void Of_when_a_direction_has_no_flights_stored_lets_it_pass_with_no_stops()
    {
        var fare = Fare("AAA", 400m, [], [Leg(14, 0, 16, 0)]);

        var option = Assert.Single(FareOptions.Of([fare], maxFlightMinutes: 120));

        Assert.Equal(0, option.OutboundStopCount);
        Assert.Equal(0, option.ReturnStopCount);
    }



    [Fact]
    public void Of_when_the_end_airports_have_time_zones_takes_the_difference_out()
    {
        var out3h = new FoundLeg(Day, new TimeOnly(8, 0), "AAA", "America/New_York", new TimeOnly(10, 0), "BBB", "America/Chicago", IsOvernight: false);
        var fare = Fare("AAA", 400m, [out3h], [Leg(14, 0, 16, 0)]);

        Assert.Empty(FareOptions.Of([fare], maxFlightMinutes: 179));
        Assert.Single(FareOptions.Of([fare], maxFlightMinutes: 180));
    }



    [Fact]
    public void Of_when_the_round_trips_are_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("fares", () => FareOptions.Of(null!, maxFlightMinutes: null));
    }



    private static FoundFare Fare
    (
        string airportCode,
        decimal amount,
        IReadOnlyList<FoundLeg> outbound,
        IReadOnlyList<FoundLeg> back
    )
    {
        return new FoundFare
        {
            SearchItemId = Stay,
            OriginAirportCode = airportCode,
            FareAmount = amount,
            Outbound = outbound,
            Return = back,
        };
    }



    private static FoundLeg Leg(int departHour, int departMinute, int arriveHour, int arriveMinute)
    {
        return new FoundLeg
        (
            Day,
            new TimeOnly(departHour, departMinute),
            "AAA",
            DepartureTimeZoneId: null,
            new TimeOnly(arriveHour, arriveMinute),
            "BBB",
            ArrivalTimeZoneId: null,
            IsOvernight: false
        );
    }
}
