using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// The higher run order runs first, and equal run orders run in the order the searches were created
/// (DESIGN §4; Barefoot#72): each lookup carries the place of the search that gives it its run order.
/// </summary>
public sealed class RunPlannerSearchRankTests
{
    private static readonly Guid MontegoBay = Id(1);

    private static readonly Guid Negril = Id(2);

    private static readonly Guid Ocho = Id(3);

    private static readonly Guid Gateway = Id(10);

    private static readonly Guid Philadelphia = Id(20);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateOnly March10 = new(2027, 3, 10);



    [Fact]
    public void Plan_when_run_orders_differ_and_tie_ranks_the_higher_first_then_by_creation()
    {
        ActiveSearch[] searches =
        [
            Search(Id(100), MontegoBay, 50),
            Search(Id(101), Negril, 75),
            Search(Id(102), Ocho, 50),
        ];

        var plan = RunPlanner.Plan(searches, Today, minimumLeadDays: 4);

        Assert.Equal
        (
            [(Negril, 75, 0), (MontegoBay, 50, 1), (Ocho, 50, 2)],
            plan.Expansion.Requests.Select(request => (request.Key.ResortId, request.RunOrder, request.SearchRank))
        );
    }



    [Fact]
    public void Plan_when_a_search_with_flights_has_a_resort_without_a_gateway_ranks_both_parts_the_same()
    {
        var search = Search(Id(100), MontegoBay, 50) with
        {
            Resorts =
            [
                new ActiveSearchResort(MontegoBay, Gateway, IsOnline: true),
                new ActiveSearchResort(Negril, GatewayAirportId: null, IsOnline: true),
            ],
            Cabin = Cabin.Economy,
            DepartureAirportIds = [Philadelphia],
        };

        var plan = RunPlanner.Plan([search, Search(Id(101), Ocho, 50)], Today, minimumLeadDays: 4);

        Assert.Equal
        (
            [(MontegoBay, 0), (Negril, 0), (Ocho, 1)],
            plan.Expansion.Requests.Select(request => (request.Key.ResortId, request.SearchRank))
        );
    }



    private static ActiveSearch Search(Guid id, Guid resort, int runOrder)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [new ActiveSearchResort(resort, Gateway, IsOnline: true)],
            Window = new OneTimeWindow(March10, March10),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = runOrder,
        };
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
