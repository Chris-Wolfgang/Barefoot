using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Results;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Results;

public sealed class ResultListsFlightOptionsTests
{
    [Fact]
    public void FlightOptionFields_when_read_orders_round_trips_by_fare_the_cheapest_first_by_default()
    {
        Assert.Equal(["fareAmount"], ResultLists.FlightOptionFields);
        Assert.Equal(new PageSort("fareAmount", IsDescending: false), ResultLists.CheapestFareFirst);
    }
}
