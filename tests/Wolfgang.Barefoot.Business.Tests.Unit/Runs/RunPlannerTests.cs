using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Runs;

/// <summary>
/// A new run covers every active search whose window has not passed and that has a resort online;
/// the others are left out with a reason (DESIGN §4 and §5).
/// </summary>
public sealed class RunPlannerTests
{
    private const int LeadDays = 4;

    private static readonly Guid MontegoBay = Id(1);

    private static readonly Guid Negril = Id(2);

    private static readonly Guid Gateway = Id(10);

    private static readonly Guid Philadelphia = Id(20);

    private static readonly Guid Mine = Id(100);

    private static readonly Guid Theirs = Id(101);

    private static readonly Guid Third = Id(102);

    private static readonly DateOnly Today = new(2027, 3, 1);

    private static readonly DateOnly March10 = new(2027, 3, 10);



    [Fact]
    public void Plan_when_there_are_no_searches_covers_nothing()
    {
        var plan = RunPlanner.Plan([], Today, LeadDays);

        Assert.Empty(plan.Searches);
        Assert.Empty(plan.Skipped);
        Assert.Empty(plan.Expansion.Requests);
        Assert.Empty(plan.Expansion.Items);
    }



    [Fact]
    public void Plan_when_a_search_can_run_resolves_its_window_and_plans_its_lookups()
    {
        var plan = RunPlanner.Plan([Search(Mine, days: 2)], Today, LeadDays);

        var planned = Assert.Single(plan.Searches);
        Assert.Equal(Mine, planned.SearchId);
        Assert.Equal(new ResolvedWindow(March10, March10.AddDays(1)), planned.Window);
        Assert.Empty(planned.OfflineResortIds);
        Assert.Empty(plan.Skipped);
        Assert.Equal
        (
            [Lookup(MontegoBay, March10), Lookup(MontegoBay, March10.AddDays(1))],
            plan.Expansion.Requests.Select(request => request.Key)
        );
        Assert.All(plan.Expansion.Items, item => Assert.Equal(Mine, item.SearchId));
    }



    [Fact]
    public void Plan_when_the_window_starts_inside_the_lead_time_starts_at_the_earliest_check_in()
    {
        var search = Search(Mine) with { Window = new OneTimeWindow(Today, Today.AddDays(LeadDays + 1)) };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal
        (
            new ResolvedWindow(Today.AddDays(LeadDays), Today.AddDays(LeadDays + 1)),
            Assert.Single(plan.Searches).Window
        );
        Assert.Equal(2, plan.Expansion.Requests.Count);
    }



    [Fact]
    public void Plan_when_a_one_time_window_has_passed_leaves_the_search_out()
    {
        var passed = Search(Mine) with { Window = new OneTimeWindow(Today.AddDays(-9), Today.AddDays(LeadDays - 1)) };

        var plan = RunPlanner.Plan([passed, Search(Theirs)], Today, LeadDays);

        var skipped = Assert.Single(plan.Skipped);
        Assert.Equal(Mine, skipped.SearchId);
        Assert.Equal(SkipKind.WindowPassed, skipped.Kind);
        Assert.Equal(new ResolvedWindow(Today.AddDays(-9), Today.AddDays(LeadDays - 1)), skipped.Window);
        Assert.Equal(Theirs, Assert.Single(plan.Searches).SearchId);
        Assert.All(plan.Expansion.Items, item => Assert.Equal(Theirs, item.SearchId));
    }



    [Fact]
    public void Plan_when_no_resort_of_a_search_is_online_leaves_the_search_out_with_its_window()
    {
        var search = Search(Mine) with
        {
            Resorts = [new ActiveSearchResort(MontegoBay, Gateway, IsOnline: false)],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        var skipped = Assert.Single(plan.Skipped);
        Assert.Equal(Mine, skipped.SearchId);
        Assert.Equal(SkipKind.NoResortOnline, skipped.Kind);
        Assert.Equal(new ResolvedWindow(March10, March10), skipped.Window);
        Assert.Empty(plan.Searches);
        Assert.Empty(plan.Expansion.Requests);
    }



    [Fact]
    public void Plan_when_the_window_has_passed_and_no_resort_is_online_says_the_window_passed()
    {
        var search = Search(Mine) with
        {
            Window = new OneTimeWindow(Today.AddDays(-9), Today),
            Resorts = [new ActiveSearchResort(MontegoBay, Gateway, IsOnline: false)],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal(SkipKind.WindowPassed, Assert.Single(plan.Skipped).Kind);
    }



    [Fact]
    public void Plan_when_some_resorts_are_offline_looks_up_the_others_and_names_the_offline_ones()
    {
        var search = Search(Mine) with
        {
            Resorts =
            [
                new ActiveSearchResort(MontegoBay, Gateway, IsOnline: false),
                new ActiveSearchResort(Negril, Gateway, IsOnline: true),
                new ActiveSearchResort(MontegoBay, Gateway, IsOnline: false),
            ],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal([MontegoBay], Assert.Single(plan.Searches).OfflineResortIds);
        Assert.Equal([Lookup(Negril, March10)], plan.Expansion.Requests.Select(request => request.Key));
    }



    [Fact]
    public void Plan_when_searches_differ_in_run_order_puts_the_highest_first_and_keeps_ties_as_given()
    {
        ActiveSearch[] searches =
        [
            Search(Mine) with { RunOrder = 25, Resorts = [Online(Negril)] },
            Search(Theirs) with { RunOrder = 75 },
            Search(Third) with { RunOrder = 25 },
        ];

        var plan = RunPlanner.Plan(searches, Today, LeadDays);

        Assert.Equal([Theirs, Mine, Third], plan.Searches.Select(search => search.SearchId));
        Assert.Equal
        (
            [Lookup(MontegoBay, March10), Lookup(Negril, March10)],
            plan.Expansion.Requests.Select(request => request.Key)
        );
        Assert.Equal([75, 25], plan.Expansion.Requests.Select(request => request.RunOrder));
    }



    [Fact]
    public void Plan_when_two_searches_want_the_same_lookup_plans_it_once()
    {
        var plan = RunPlanner.Plan([Search(Mine), Search(Theirs)], Today, LeadDays);

        Assert.Single(plan.Expansion.Requests);
        Assert.Equal([Mine, Theirs], plan.Expansion.Items.Select(item => item.SearchId));
    }



    [Fact]
    public void Plan_when_a_search_includes_flights_plans_a_flight_set_for_each_lookup()
    {
        var plan = RunPlanner.Plan([WithFlights(Search(Mine))], Today, LeadDays);

        var item = Assert.Single(plan.Expansion.Items);
        Assert.Equal(Cabin.Business, item.Cabin);
        var flights = Assert.Single(plan.Expansion.FlightSets);
        Assert.Equal(Philadelphia, flights.OriginAirportId);
        Assert.Equal(Gateway, flights.GatewayAirportId);
        Assert.Equal([flights], item.FlightSets);
    }



    [Fact]
    public void Plan_when_a_resort_of_a_flight_search_has_no_gateway_looks_it_up_for_rooms_alone()
    {
        var search = WithFlights(Search(Mine)) with
        {
            Resorts = [Online(MontegoBay), new ActiveSearchResort(Negril, GatewayAirportId: null, IsOnline: true)],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal(2, plan.Expansion.Requests.Count);
        Assert.Single(plan.Expansion.FlightSets);
        var flown = Assert.Single(plan.Expansion.Items, item => item.Request.ResortId == MontegoBay);
        var roomsAlone = Assert.Single(plan.Expansion.Items, item => item.Request.ResortId == Negril);
        Assert.Single(flown.FlightSets);
        Assert.Equal(Cabin.Business, flown.Cabin);
        Assert.Empty(roomsAlone.FlightSets);
        Assert.Null(roomsAlone.Cabin);
        Assert.Equal(Mine, roomsAlone.SearchId);
        Assert.Single(plan.Searches);
    }



    [Fact]
    public void Plan_when_no_resort_of_a_flight_search_has_a_gateway_plans_rooms_and_no_flights()
    {
        var search = WithFlights(Search(Mine)) with
        {
            Resorts = [new ActiveSearchResort(MontegoBay, GatewayAirportId: null, IsOnline: true)],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Single(plan.Expansion.Requests);
        Assert.Empty(plan.Expansion.FlightSets);
        Assert.Null(Assert.Single(plan.Expansion.Items).Cabin);
    }



    [Fact]
    public void Plan_when_a_search_without_flights_has_a_resort_without_a_gateway_plans_its_rooms()
    {
        var search = Search(Mine) with
        {
            Resorts = [new ActiveSearchResort(MontegoBay, GatewayAirportId: null, IsOnline: true)],
        };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal([Lookup(MontegoBay, March10)], plan.Expansion.Requests.Select(request => request.Key));
        Assert.Empty(plan.Expansion.FlightSets);
    }



    [Fact]
    public void Plan_when_a_search_carries_children_and_infants_plans_the_lookup_for_the_whole_party()
    {
        var search = Search(Mine) with { NightCount = 5, AdultCount = 1, ChildCount = 2, InfantCount = 1 };

        var plan = RunPlanner.Plan([search], Today, LeadDays);

        Assert.Equal
        (
            new LookupKey(MontegoBay, March10, March10.AddDays(5), 1, 2, 1),
            Assert.Single(plan.Expansion.Requests).Key
        );
    }



    [Fact]
    public void Plan_when_a_search_that_runs_is_not_valid_throws()
    {
        var search = Search(Mine) with { NightCount = 0 };

        Assert.Throws<ArgumentException>(() => RunPlanner.Plan([search], Today, LeadDays));
    }



    [Fact]
    public void Plan_when_the_searches_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("searches", () => RunPlanner.Plan(null!, Today, LeadDays));
    }



    private static ActiveSearch Search(Guid id, int days = 1)
    {
        return new ActiveSearch
        {
            SearchId = id,
            Resorts = [Online(MontegoBay)],
            Window = new OneTimeWindow(March10, March10.AddDays(days - 1)),
            NightCount = 7,
            AdultCount = 2,
            RunOrder = 50,
        };
    }



    private static ActiveSearch WithFlights(ActiveSearch search)
    {
        return search with { Cabin = Cabin.Business, DepartureAirportIds = [Philadelphia] };
    }



    private static ActiveSearchResort Online(Guid resort)
    {
        return new ActiveSearchResort(resort, Gateway, IsOnline: true);
    }



    private static LookupKey Lookup(Guid resort, DateOnly checkIn)
    {
        return new LookupKey(resort, checkIn, checkIn.AddDays(7), 2, 0, 0);
    }



    private static Guid Id(int number)
    {
        return new Guid(number, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
