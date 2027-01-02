using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

/// <summary>
/// A refused snapshot changes nothing, so a set of changes with a refusal reason carries no entry to
/// add, update or deactivate (Barefoot#948).
/// </summary>
public sealed class CatalogChangesTests
{
    private const string Refused = "The snapshot names no airports. Nothing was changed.";

    private static readonly DateTimeOffset Received = new(2026, 12, 31, 6, 0, 0, TimeSpan.Zero);

    private static readonly AirportSnapshotEntry Alpha = new("AAA", "Alpha Field", "Alphaville", "AL", "Exampleland");



    [Fact]
    public void Constructor_when_refused_with_empty_lists_keeps_the_reason()
    {
        var changes = new CatalogChanges<AirportSnapshotEntry>(Received, [], [], [], 2, Refused);

        Assert.Equal(Refused, changes.RefusalReason);
        Assert.Empty(changes.Added);
        Assert.Empty(changes.Updated);
        Assert.Empty(changes.Deactivated);
    }



    [Fact]
    public void Constructor_when_applied_keeps_its_entries_and_no_reason()
    {
        var changes = new CatalogChanges<AirportSnapshotEntry>(Received, [Alpha], [Alpha], ["BBB"], 0, RefusalReason: null);

        Assert.Null(changes.RefusalReason);
        Assert.Single(changes.Added);
        Assert.Single(changes.Updated);
        Assert.Single(changes.Deactivated);
    }



    [Fact]
    public void Constructor_when_refused_with_an_entry_to_add_throws()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new CatalogChanges<AirportSnapshotEntry>(Received, [Alpha], [], [], 0, Refused)
        );

        Assert.Equal("RefusalReason", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_refused_with_an_entry_to_update_throws()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new CatalogChanges<AirportSnapshotEntry>(Received, [], [Alpha], [], 0, Refused)
        );

        Assert.Equal("RefusalReason", exception.ParamName);
    }



    [Fact]
    public void Constructor_when_refused_with_a_code_to_deactivate_throws()
    {
        var exception = Assert.Throws<ArgumentException>
        (
            () => new CatalogChanges<AirportSnapshotEntry>(Received, [], [], ["AAA"], 0, Refused)
        );

        Assert.Equal("RefusalReason", exception.ParamName);
    }
}
