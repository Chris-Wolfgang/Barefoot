using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Tests.Unit.Catalog;

public sealed class CatalogErrorsTests
{
    [Fact]
    public void SnapshotRefused_when_read_is_the_422_of_ADR_0017()
    {
        Assert.Equal("catalog.snapshot_refused", CatalogErrors.SnapshotRefused.Name);
        Assert.Equal(422, CatalogErrors.SnapshotRefused.Status);
        Assert.Equal(ErrorSeverity.Error, CatalogErrors.SnapshotRefused.Severity);
    }



    [Fact]
    public void SnapshotRefused_when_formatted_is_the_sentence_it_is_given()
    {
        Assert.Equal("Nothing was changed.", CatalogErrors.SnapshotRefused.Format("Nothing was changed."));
    }
}
