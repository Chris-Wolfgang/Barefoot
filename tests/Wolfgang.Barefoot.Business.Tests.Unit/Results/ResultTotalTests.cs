using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// A row's total is the room plus the cheapest airfare of any departure airport, or the room alone
/// (DESIGN §12, Results).
/// </summary>
public sealed class ResultTotalTests
{
    [Fact]
    public void Of_when_there_are_no_flights_is_the_room_alone_with_no_airport()
    {
        var total = ResultTotal.Of(4100.50m, []);

        Assert.Equal(new ResultTotal(4100.50m, AirportCode: null), total);
    }



    [Fact]
    public void Of_when_there_are_flights_adds_the_cheapest_fare_of_any_airport_and_names_it()
    {
        var total = ResultTotal.Of(4100.50m, [Range("AAA", 912.40m, 2000m), Range("HHH", 640.10m, 3000m)]);

        Assert.Equal(4740.60m, total.Amount);
        Assert.Equal("HHH", total.AirportCode);
    }



    [Fact]
    public void Of_when_two_airports_have_the_same_cheapest_fare_names_the_one_whose_code_comes_first()
    {
        var total = ResultTotal.Of(4000m, [Range("HHH", 640m, 700m), Range("AAA", 640m, 900m)]);

        Assert.Equal(new ResultTotal(4640m, "AAA"), total);
    }



    [Fact]
    public void Of_when_the_flights_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("flights", () => ResultTotal.Of(1m, null!));
    }



    private static ResultFlightsResponse Range(string airportCode, decimal cheapest, decimal dearest)
    {
        return new ResultFlightsResponse(Guid.NewGuid(), airportCode, cheapest, dearest, OptionCount: 2);
    }
}
