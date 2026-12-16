using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Catalog;

/// <summary>
/// A catalog kind that is not defined is refused with a sentence that says so.
/// </summary>
public sealed class SnapshotSafetyMessageTests
{
    [Fact]
    public void RefusalReason_when_the_kind_is_not_defined_says_so()
    {
        var thrown = Assert.Throws<ArgumentOutOfRangeException>("kind", () => SnapshotSafety.RefusalReason((CatalogKind)2, [], []));

        Assert.StartsWith("The kind is not a defined value.", thrown.Message, StringComparison.Ordinal);
    }
}
