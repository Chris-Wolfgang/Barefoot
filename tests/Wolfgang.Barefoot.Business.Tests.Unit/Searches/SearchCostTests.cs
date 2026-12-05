using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Searches;

/// <summary>
/// The search editor's footer counts what a search adds to a run: resorts × check-in dates → room
/// lookups, airports → flight lookups (DESIGN §12, Search editor).
/// </summary>
public sealed class SearchCostTests
{
    private static readonly Guid ResortA = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private static readonly Guid ResortB = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000002");

    private static readonly Guid ResortC = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000003");

    private static readonly Guid GatewayX = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000001");

    private static readonly Guid GatewayY = Guid.Parse("bbbbbbbb-0000-0000-0000-000000000002");

    private static readonly Guid Home1 = Guid.Parse("cccccccc-0000-0000-0000-000000000001");

    private static readonly Guid Home2 = Guid.Parse("cccccccc-0000-0000-0000-000000000002");



    [Fact]
    public void Of_when_the_search_has_no_flights_counts_resorts_times_check_in_dates_and_no_flight_lookups()
    {
        var cost = SearchCost.Of(Search(days: 3, [new(ResortA, GatewayX), new(ResortB, GatewayY)]));

        Assert.Equal(2, cost.ResortCount);
        Assert.Equal(3, cost.CheckInCount);
        Assert.Equal(6, cost.RoomLookupCount);
        Assert.Equal(0, cost.AirportCount);
        Assert.Equal(0, cost.FlightLookupCount);
        Assert.Equal(6, cost.LookupCount);
    }



    [Fact]
    public void Of_when_the_search_has_flights_counts_a_flight_lookup_per_airport_gateway_and_check_in_date()
    {
        var cost = SearchCost.Of
        (
            Search(days: 3, [new(ResortA, GatewayX), new(ResortB, GatewayY)], Home1, Home2)
        );

        Assert.Equal(new SearchCost(ResortCount: 2, CheckInCount: 3, RoomLookupCount: 6, AirportCount: 2, FlightLookupCount: 12), cost);
        Assert.Equal(18, cost.LookupCount);
    }



    [Fact]
    public void Of_when_resorts_share_a_gateway_airport_counts_their_flight_lookups_once()
    {
        var cost = SearchCost.Of
        (
            Search(days: 2, [new(ResortA, GatewayX), new(ResortB, GatewayX), new(ResortC, GatewayY)], Home1)
        );

        Assert.Equal(new SearchCost(ResortCount: 3, CheckInCount: 2, RoomLookupCount: 6, AirportCount: 1, FlightLookupCount: 4), cost);
    }



    [Fact]
    public void Of_when_a_resort_or_an_airport_is_listed_twice_counts_it_once()
    {
        var cost = SearchCost.Of
        (
            Search(days: 1, [new(ResortA, GatewayX), new(ResortA, GatewayX)], Home1, Home1)
        );

        Assert.Equal(new SearchCost(ResortCount: 1, CheckInCount: 1, RoomLookupCount: 1, AirportCount: 1, FlightLookupCount: 1), cost);
    }



    [Fact]
    public void Of_when_the_search_is_one_the_expander_refuses_throws()
    {
        var search = Search(days: 1, [new(ResortA, GatewayX)]) with { NightCount = 0 };

        Assert.Throws<ArgumentException>(() => SearchCost.Of(search));
    }



    [Fact]
    public void Of_when_the_search_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("search", () => SearchCost.Of(null!));
    }



    [Theory]
    [InlineData(0, 0)]
    [InlineData(10, 1)]
    [InlineData(20, 2)]
    [InlineData(20.01, 3)]
    [InlineData(3.25, 1)]
    public void MinutesAt_when_given_seconds_is_the_time_of_every_lookup_rounded_up_to_a_whole_minute(double seconds, int expected)
    {
        var cost = new SearchCost(ResortCount: 2, CheckInCount: 2, RoomLookupCount: 4, AirportCount: 1, FlightLookupCount: 2);

        Assert.Equal(expected, cost.MinutesAt((decimal)seconds));
    }



    [Fact]
    public void MinutesAt_when_the_search_adds_no_lookup_is_zero()
    {
        var cost = new SearchCost(ResortCount: 0, CheckInCount: 0, RoomLookupCount: 0, AirportCount: 0, FlightLookupCount: 0);

        Assert.Equal(0, cost.MinutesAt(30m));
    }



    [Fact]
    public void MinutesAt_when_the_seconds_are_negative_throws()
    {
        var cost = new SearchCost(ResortCount: 1, CheckInCount: 1, RoomLookupCount: 1, AirportCount: 0, FlightLookupCount: 0);

        Assert.Throws<ArgumentOutOfRangeException>("secondsPerLookup", () => cost.MinutesAt(-0.01m));
    }



    private static SearchToExpand Search(int days, ExpandResort[] resorts, params Guid[] airports)
    {
        var first = new DateOnly(2027, 2, 24);

        return new SearchToExpand
        {
            SearchId = Guid.Parse("dddddddd-0000-0000-0000-000000000001"),
            Resorts = resorts,
            Window = new ResolvedWindow(first, first.AddDays(days - 1)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
            Cabin = airports.Length == 0 ? null : Cabin.Economy,
            DepartureAirportIds = airports,
        };
    }
}
