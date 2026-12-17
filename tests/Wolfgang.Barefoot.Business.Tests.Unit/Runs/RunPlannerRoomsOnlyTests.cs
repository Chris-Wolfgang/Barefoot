using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A search without flights is planned as one part: its resorts are looked up in the order given,
/// whether or not they have a gateway airport.
/// </summary>
public sealed class RunPlannerRoomsOnlyTests
{
    private const int LeadDays = 4;

    private static readonly Guid MontegoBay = Id(1);

    private static readonly Guid Negril = Id(2);

    private static readonly Guid Gateway = Id(10);

    private static readonly Guid Mine = Id(100);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateOnly March10 = new(2027, 3, 10);



    [Fact]
    public void Plan_when_a_search_without_flights_has_resorts_with_and_without_a_gateway_looks_them_up_in_the_order_given()
    {
        var search = new ActiveSearch
        {
            SearchId = Mine,
            Resorts =
            [
                new ActiveSearchResort(Negril, GatewayAirportId: null, IsOnline: true),
                new ActiveSearchResort(MontegoBay, Gateway, IsOnline: true),
            ],
            Window = new OneTimeWindow(March10, March10),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal
        (
            [Lookup(Negril), Lookup(MontegoBay)],
            plan.Expansion.Requests.Select(request => request.Key)
        );
        Assert.Empty(plan.Expansion.FlightSets);
        Assert.All(plan.Expansion.Items, item => Assert.Null(item.Cabin));
    }



    private static LookupKey Lookup(Guid resort)
    {
        return new LookupKey(resort, March10, March10.AddDays(7), 2, 0, 0);
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
