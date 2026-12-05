using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A snapshot is compared with the catalog: what is new is added, what differs is updated, what is
/// gone is deactivated, and a suspicious snapshot changes nothing (Barefoot#90).
/// </summary>
public sealed class SnapshotPlannerTests
{
    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");

    private static readonly AirportSnapshotEntry Bravo = new("BBB", "Bravo Field", "Bravotown", null, "Exampleland");

    private static readonly AirportSnapshotEntry Charlie = new("CCC", "Charlie Field", "Charlieton", null, "Exampleland");

    private static readonly ResortSnapshotEntry Cove = new("COV", "Sample Cove", Brand.Sandals, "Example Island", "AAA");

    private static readonly ResortSnapshotEntry Dune = new("DUN", "Sample Dune", Brand.Beaches, "Example Island", null);

    private static readonly string[] Airports = ["AAA", "BBB"];

    private static readonly ResortSnapshotEntry Elm = new("ELM", "Sample Elm", Brand.Sandals, "Other Island", "BBB");



    [Fact]
    public void Plan_when_the_catalog_is_empty_adds_every_airport_in_code_order()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([Bravo, Alpha]), []);

        Assert.Equal([Alpha, Bravo], plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
        Assert.Empty(plan.Warnings);
        Assert.Null(plan.RefusalReason);
        Assert.False(plan.IsRefused);
    }



    [Fact]
    public void Plan_when_the_snapshot_matches_the_catalog_changes_nothing()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([Alpha, Bravo]), [Active(Alpha), Active(Bravo)]);

        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
        Assert.False(plan.IsRefused);
    }



    [Fact]
    public void Plan_when_an_airport_has_other_facts_updates_it_with_the_new_ones()
    {
        var renamed = Alpha with { Name = "Alpha International" };

        var plan = SnapshotPlanner.Plan(new AirportSnapshot([renamed, Bravo]), [Active(Alpha), Active(Bravo)]);

        Assert.Empty(plan.Added);
        Assert.Equal([renamed], plan.Updated);
        Assert.Empty(plan.Deactivated);
    }



    [Fact]
    public void Plan_when_an_inactive_airport_is_named_again_updates_it()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([Alpha, Bravo]), [Inactive(Alpha), Active(Bravo)]);

        Assert.Empty(plan.Added);
        Assert.Equal([Alpha], plan.Updated);
        Assert.Empty(plan.Deactivated);
    }



    [Fact]
    public void Plan_when_an_active_airport_is_not_named_deactivates_it()
    {
        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha, Bravo]),
            [Active(Charlie), Active(Alpha), Active(Bravo)]
        );

        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Equal(["CCC"], plan.Deactivated);
    }



    [Fact]
    public void Plan_when_several_airports_are_not_named_deactivates_them_in_code_order()
    {
        var delta = Alpha with { Code = "DDD" };

        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha, Bravo]),
            [Active(delta), Active(Bravo), Active(Charlie), Active(Alpha)]
        );

        Assert.Equal(["CCC", "DDD"], plan.Deactivated);
    }



    [Fact]
    public void Plan_when_an_inactive_airport_is_not_named_leaves_it_alone()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([Alpha]), [Active(Alpha), Inactive(Bravo)]);

        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
    }



    [Fact]
    public void Plan_when_a_code_is_read_in_another_case_takes_it_for_the_stored_one()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([Alpha with { Code = " aaa " }]), [Active(Alpha)]);

        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
    }



    [Fact]
    public void Plan_when_airports_disagree_leaves_that_code_untouched_and_warns()
    {
        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha, Alpha with { City = "Elsewhere" }, Bravo]),
            [Active(Alpha), Active(Bravo)]
        );

        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
        Assert.Equal
        (
            ["The airport AAA appears 2 times with different details. It was left untouched."],
            plan.Warnings
        );
    }



    [Fact]
    public void Plan_when_the_only_named_airport_disagrees_with_itself_is_not_refused()
    {
        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha, Alpha with { City = "Elsewhere" }]),
            [Active(Alpha)]
        );

        Assert.False(plan.IsRefused);
        Assert.Empty(plan.Deactivated);
        Assert.Single(plan.Warnings);
    }



    [Fact]
    public void Plan_when_the_airport_snapshot_is_empty_refuses_it_and_changes_nothing()
    {
        var plan = SnapshotPlanner.Plan(new AirportSnapshot([]), [Active(Alpha), Active(Bravo)]);

        Assert.True(plan.IsRefused);
        Assert.Equal("The snapshot names no airports. Nothing was changed.", plan.RefusalReason);
        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
    }



    [Fact]
    public void Plan_when_more_than_half_of_the_airports_would_go_refuses_it_and_keeps_the_warnings()
    {
        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha with { Name = "Renamed" }, Charlie with { Code = "" }]),
            [Active(Alpha), Active(Bravo), Active(Charlie)]
        );

        Assert.Equal
        (
            "The snapshot would take 2 of the 3 active airports offline, more than 50 %. Nothing was changed.",
            plan.RefusalReason
        );
        Assert.Empty(plan.Added);
        Assert.Empty(plan.Updated);
        Assert.Empty(plan.Deactivated);
        Assert.Equal(["1 airport entries have no code. They were skipped."], plan.Warnings);
    }



    [Fact]
    public void Plan_when_inactive_airports_are_not_named_does_not_count_them_towards_the_limit()
    {
        var plan = SnapshotPlanner.Plan
        (
            new AirportSnapshot([Alpha]),
            [Active(Alpha), Inactive(Bravo), Inactive(Charlie)]
        );

        Assert.False(plan.IsRefused);
    }



    [Fact]
    public void Plan_when_given_no_airport_catalog_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotPlanner.Plan(new AirportSnapshot([Alpha]), null!)
        );

        Assert.Equal("catalog", thrown.ParamName);
    }



    [Fact]
    public void Plan_when_given_no_airport_snapshot_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotPlanner.Plan(null!, [])
        );

        Assert.Equal("snapshot", thrown.ParamName);
    }



    [Fact]
    public void Plan_when_resorts_are_new_changed_and_gone_plans_each()
    {
        var moved = Dune with { GatewayAirportCode = "BBB" };
        var fern = Cove with { Code = "FRN" };

        var plan = SnapshotPlanner.Plan
        (
            new ResortSnapshot([fern, moved, Cove]),
            [Active(Cove), Active(Dune), Active(Elm)],
            Airports
        );

        Assert.Equal([fern], plan.Added);
        Assert.Equal([moved], plan.Updated);
        Assert.Equal(["ELM"], plan.Deactivated);
        Assert.False(plan.IsRefused);
    }



    [Fact]
    public void Plan_when_an_offline_resort_is_listed_again_updates_it()
    {
        var plan = SnapshotPlanner.Plan(new ResortSnapshot([Cove, Dune]), [Active(Cove), Inactive(Dune)], Airports);

        Assert.Equal([Dune], plan.Updated);
    }



    [Fact]
    public void Plan_when_the_resort_snapshot_is_empty_refuses_it()
    {
        var plan = SnapshotPlanner.Plan(new ResortSnapshot([]), [Active(Cove)], Airports);

        Assert.Equal("The snapshot names no resorts. Nothing was changed.", plan.RefusalReason);
    }



    [Fact]
    public void Plan_when_given_no_resort_catalog_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotPlanner.Plan(new ResortSnapshot([Cove]), null!, Airports)
        );

        Assert.Equal("catalog", thrown.ParamName);
    }



    [Fact]
    public void Plan_when_given_no_airport_codes_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotPlanner.Plan(new ResortSnapshot([Cove]), [], null!)
        );

        Assert.Equal("airportCodes", thrown.ParamName);
    }



    [Fact]
    public void Plan_when_a_gateway_is_not_an_airport_of_the_catalog_compares_it_as_no_gateway()
    {
        var stored = Cove with { GatewayAirportCode = null };

        var unchanged = SnapshotPlanner.Plan(new ResortSnapshot([Cove]), [Active(stored)], []);
        var nowStorable = SnapshotPlanner.Plan(new ResortSnapshot([Cove]), [Active(stored)], Airports);
        var added = SnapshotPlanner.Plan(new ResortSnapshot([Cove]), [], []);

        Assert.Empty(unchanged.Updated);
        Assert.Equal([Cove], nowStorable.Updated);
        Assert.Equal([Cove], added.Added);
    }



    [Fact]
    public void Plan_when_given_no_resort_snapshot_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotPlanner.Plan(null!, [], Airports)
        );

        Assert.Equal("snapshot", thrown.ParamName);
    }



    [Fact]
    public void ToResponse_when_the_plan_is_applied_gives_the_three_counts_and_the_warnings()
    {
        var plan = new SnapshotPlan<AirportSnapshotEntry>
        (
            [Alpha, Bravo, Charlie],
            [Alpha, Bravo],
            ["ZZZ"],
            ["A warning."],
            RefusalReason: null
        );

        var response = plan.ToResponse();

        Assert.Equal(3, response.AddedCount);
        Assert.Equal(2, response.UpdatedCount);
        Assert.Equal(1, response.DeactivatedCount);
        Assert.Equal(["A warning."], response.Warnings);
    }



    private static CatalogEntry<T> Active<T>(T facts)
        where T : notnull
    {
        return new CatalogEntry<T>(facts, IsActive: true);
    }



    private static CatalogEntry<T> Inactive<T>(T facts)
        where T : notnull
    {
        return new CatalogEntry<T>(facts, IsActive: false);
    }
}
