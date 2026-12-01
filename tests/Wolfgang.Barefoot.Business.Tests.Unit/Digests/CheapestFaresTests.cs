using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Digests;

/// <summary>
/// A digest shows the cheapest airfare from each departure airport, among the round trips within
/// the limit on stops (DESIGN §4 and §9).
/// </summary>
public sealed class CheapestFaresTests
{
    [Fact]
    public void PerAirport_when_there_are_no_round_trips_gives_nothing()
    {
        Assert.Empty(CheapestFares.PerAirport([], maxStopCount: null));
        Assert.Empty(CheapestFares.PerAirport([], maxStopCount: 1));
    }



    [Fact]
    public void PerAirport_when_an_airport_has_several_round_trips_gives_its_cheapest()
    {
        FareOption[] options =
        [
            new("HHH", 912.40m, 0, 0),
            new("HHH", 640.10m, 1, 1),
            new("HHH", 640.11m, 0, 0),
        ];

        Assert.Equal([new DigestFlightPrice("HHH", 640.10m)], CheapestFares.PerAirport(options, maxStopCount: null));
    }



    [Fact]
    public void PerAirport_when_there_are_several_airports_gives_one_price_each_cheapest_first()
    {
        FareOption[] options =
        [
            new("HHH", 912.40m, 0, 0),
            new("AAA", 1040.00m, 0, 0),
            new("BBB", 500.00m, 2, 2),
            new("AAA", 1100.00m, 0, 0),
        ];

        Assert.Equal
        (
            [new DigestFlightPrice("BBB", 500.00m), new DigestFlightPrice("HHH", 912.40m), new DigestFlightPrice("AAA", 1040.00m)],
            CheapestFares.PerAirport(options, maxStopCount: null)
        );
    }



    [Fact]
    public void PerAirport_when_two_airports_have_the_same_fare_orders_them_by_code()
    {
        FareOption[] options = [new("HHH", 700m, 0, 0), new("AAA", 700m, 0, 0), new("aaa", 700m, 0, 0)];

        Assert.Equal
        (
            ["AAA", "HHH", "aaa"],
            CheapestFares.PerAirport(options, maxStopCount: null).Select(price => price.AirportCode)
        );
    }



    [Theory]
    [InlineData(1, 0)]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    public void PerAirport_when_either_direction_has_more_stops_than_the_limit_leaves_the_round_trip_out(int outbound, int back)
    {
        FareOption[] options = [new("HHH", 500m, outbound, back), new("HHH", 900m, 0, 0)];

        Assert.Equal([new DigestFlightPrice("HHH", 900m)], CheapestFares.PerAirport(options, maxStopCount: 0));
    }



    [Fact]
    public void PerAirport_when_both_directions_are_at_the_limit_keeps_the_round_trip()
    {
        FareOption[] options = [new("HHH", 500m, 1, 1), new("HHH", 900m, 0, 0)];

        Assert.Equal([new DigestFlightPrice("HHH", 500m)], CheapestFares.PerAirport(options, maxStopCount: 1));
    }



    [Fact]
    public void PerAirport_when_no_round_trip_of_an_airport_is_within_the_limit_leaves_the_airport_out()
    {
        FareOption[] options = [new("HHH", 500m, 2, 0), new("AAA", 900m, 1, 1)];

        Assert.Equal([new DigestFlightPrice("AAA", 900m)], CheapestFares.PerAirport(options, maxStopCount: 1));
        Assert.Empty(CheapestFares.PerAirport(options, maxStopCount: 0));
    }



    [Fact]
    public void PerAirport_when_the_round_trips_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("options", () => CheapestFares.PerAirport(null!, maxStopCount: null));
    }
}
