using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A suspicious snapshot is refused as a whole: an empty one, and one that would take more than half
/// of the catalog offline (Barefoot#90).
/// </summary>
public sealed class SnapshotSafetyTests
{
    private static readonly string[] FourActive = ["AAA", "BBB", "CCC", "DDD"];



    [Fact]
    public void RefusalReason_when_the_snapshot_names_no_resorts_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, FourActive, []);

        Assert.Equal("The snapshot names no resorts. Nothing was changed.", reason);
    }



    [Fact]
    public void RefusalReason_when_the_snapshot_names_no_airports_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Airports, FourActive, []);

        Assert.Equal("The snapshot names no airports. Nothing was changed.", reason);
    }



    [Fact]
    public void RefusalReason_when_the_snapshot_and_the_catalog_are_both_empty_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, [], []);

        Assert.Equal("The snapshot names no resorts. Nothing was changed.", reason);
    }



    [Fact]
    public void RefusalReason_when_the_catalog_is_empty_allows_a_snapshot_of_one()
    {
        Assert.Null(SnapshotSafety.RefusalReason(CatalogKind.Resorts, [], ["AAA"]));
    }



    [Fact]
    public void RefusalReason_when_every_active_code_is_named_allows_it()
    {
        Assert.Null(SnapshotSafety.RefusalReason(CatalogKind.Airports, FourActive, ["DDD", "CCC", "BBB", "AAA", "EEE"]));
    }



    [Fact]
    public void RefusalReason_when_exactly_half_would_go_offline_allows_it()
    {
        Assert.Null(SnapshotSafety.RefusalReason(CatalogKind.Resorts, FourActive, ["AAA", "BBB"]));
    }



    [Fact]
    public void RefusalReason_when_one_more_than_half_would_go_offline_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, FourActive, ["AAA"]);

        Assert.Equal
        (
            "The snapshot would take 3 of the 4 active resorts offline, more than 50 %. Nothing was changed.",
            reason
        );
    }



    [Fact]
    public void RefusalReason_when_a_near_empty_snapshot_names_only_new_codes_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Airports, FourActive, ["ZZZ"]);

        Assert.Equal
        (
            "The snapshot would take 4 of the 4 active airports offline, more than 50 %. Nothing was changed.",
            reason
        );
    }



    [Fact]
    public void RefusalReason_when_the_only_active_code_is_gone_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, ["AAA"], ["BBB"]);

        Assert.Equal
        (
            "The snapshot would take 1 of the 1 active resorts offline, more than 50 %. Nothing was changed.",
            reason
        );
    }



    [Fact]
    public void RefusalReason_when_one_of_three_would_go_offline_allows_it()
    {
        Assert.Null(SnapshotSafety.RefusalReason(CatalogKind.Resorts, ["AAA", "BBB", "CCC"], ["AAA", "BBB"]));
    }



    [Fact]
    public void RefusalReason_when_two_of_three_would_go_offline_refuses_it()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, ["AAA", "BBB", "CCC"], ["AAA"]);

        Assert.Equal
        (
            "The snapshot would take 2 of the 3 active resorts offline, more than 50 %. Nothing was changed.",
            reason
        );
    }



    [Fact]
    public void RefusalReason_when_codes_are_repeated_counts_each_once()
    {
        string[] active = ["AAA", "AAA", "BBB"];

        Assert.Null(SnapshotSafety.RefusalReason(CatalogKind.Resorts, active, ["AAA", "AAA"]));
    }



    [Fact]
    public void RefusalReason_when_a_code_differs_only_in_case_takes_it_for_another_code()
    {
        var reason = SnapshotSafety.RefusalReason(CatalogKind.Resorts, ["AAA"], ["aaa"]);

        Assert.NotNull(reason);
    }



    [Fact]
    public void RefusalReason_when_the_kind_is_not_defined_throws()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>
        (
            () => SnapshotSafety.RefusalReason((CatalogKind)2, FourActive, FourActive)
        );

        Assert.Equal("kind", thrown.ParamName);
    }



    [Fact]
    public void RefusalReason_when_the_active_codes_are_null_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotSafety.RefusalReason(CatalogKind.Resorts, null!, FourActive)
        );

        Assert.Equal("activeCodes", thrown.ParamName);
    }



    [Fact]
    public void RefusalReason_when_the_named_codes_are_null_throws()
    {
        var thrown = Assert.Throws<ArgumentNullException>
        (
            () => SnapshotSafety.RefusalReason(CatalogKind.Resorts, FourActive, null!)
        );

        Assert.Equal("namedCodes", thrown.ParamName);
    }
}
