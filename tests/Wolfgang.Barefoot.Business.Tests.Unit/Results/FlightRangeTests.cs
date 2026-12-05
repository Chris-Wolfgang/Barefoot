using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// An airport button shows the fare range and the option count of its flight set; an airport with
/// no round trip has no button (DESIGN §12, Results).
/// </summary>
public sealed class FlightRangeTests
{
    private static readonly Guid SetA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    private static readonly Guid SetB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");



    [Fact]
    public void Of_when_the_set_has_round_trips_is_the_lowest_the_highest_and_the_count()
    {
        var range = FlightRange.Of(SetA, "HHH", [912.40m, 640.10m, 700m]);

        Assert.Equal(new ResultFlightsResponse(SetA, "HHH", 640.10m, 912.40m, 3), range);
    }



    [Fact]
    public void Of_when_the_set_has_one_round_trip_has_the_same_fare_at_both_ends()
    {
        var range = FlightRange.Of(SetA, "HHH", [640.10m]);

        Assert.Equal(new ResultFlightsResponse(SetA, "HHH", 640.10m, 640.10m, 1), range);
    }



    [Fact]
    public void Of_when_the_set_has_no_round_trip_is_null()
    {
        Assert.Null(FlightRange.Of(SetA, "HHH", []));
    }



    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Of_when_the_airport_code_is_blank_throws(string code)
    {
        Assert.Throws<ArgumentException>("airportCode", () => FlightRange.Of(SetA, code, [1m]));
    }



    [Fact]
    public void Of_when_the_airport_code_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("airportCode", () => FlightRange.Of(SetA, null!, [1m]));
    }



    [Fact]
    public void Of_when_the_fares_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("fareAmounts", () => FlightRange.Of(SetA, "HHH", null!));
    }



    [Fact]
    public void InOrder_when_given_ranges_lists_them_by_airport_code_and_leaves_out_the_empty_ones()
    {
        var zzz = new ResultFlightsResponse(SetA, "ZZZ", 1m, 2m, 2);
        var hhh = new ResultFlightsResponse(SetB, "HHH", 3m, 4m, 2);

        var ordered = FlightRange.InOrder([zzz, null, hhh]);

        Assert.Equal([hhh, zzz], ordered);
    }



    [Fact]
    public void InOrder_when_two_sets_share_an_airport_lists_them_by_set()
    {
        var second = new ResultFlightsResponse(SetB, "HHH", 1m, 2m, 2);
        var first = new ResultFlightsResponse(SetA, "HHH", 3m, 4m, 2);

        var ordered = FlightRange.InOrder([second, first]);

        Assert.Equal([first, second], ordered);
    }



    [Fact]
    public void InOrder_when_the_ranges_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("ranges", () => FlightRange.InOrder(null!));
    }
}
