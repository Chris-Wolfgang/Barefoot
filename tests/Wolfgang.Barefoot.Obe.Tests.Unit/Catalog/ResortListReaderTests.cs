using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// The resorts and their gateways are read from the page data, and a page that does not carry them
/// is refused (docs/API-NOTES.md, "Catalogs"; Barefoot#89).
/// </summary>
public sealed class ResortListReaderTests
{
    [Fact]
    public void TryRead_when_the_page_lists_resorts_and_gateways_reads_them_in_page_order()
    {
        Assert.True(ResortListReader.TryRead(CatalogPages.Vacation(), out var snapshot, out var error));
        Assert.Null(error);
        Assert.Equal
        (
            [
                new ResortSnapshotEntry("RA", "Bay Resort", Brand.Sandals, "St. Lucia", "UVF"),
                new ResortSnapshotEntry("RB", "Hill Resort & Spa", Brand.Sandals, "Jamaica", "MBJ"),
                new ResortSnapshotEntry("RC", "Cove Resort", Brand.Sandals, "Antigua", GatewayAirportCode: null),
            ],
            snapshot.Resorts
        );
    }



    [Fact]
    public void TryRead_when_a_code_repeats_keeps_the_first_resort_and_the_first_gateway()
    {
        var page = CatalogPages.Page
        (
            """[{"rstCode":"RA","name":"Bay Resort","country":"St. Lucia"},{"rstCode":"RA","name":"Other","country":"Other"}]""",
            """[{"resortCode":"RA","gateway":"UVF"},{"resortCode":"RA","gateway":"MBJ"}]"""
        );

        Assert.True(ResortListReader.TryRead(page, out var snapshot, out _));
        Assert.Equal
        (
            new ResortSnapshotEntry("RA", "Bay Resort", Brand.Sandals, "St. Lucia", "UVF"),
            Assert.Single(snapshot.Resorts)
        );
    }



    [Theory]
    [InlineData("""{"rstCode":"ra","name":"Bay Resort","country":"St. Lucia"}""")]
    [InlineData("""{"rstCode":"","name":"Bay Resort","country":"St. Lucia"}""")]
    [InlineData("""{"rstCode":"RB","country":"St. Lucia"}""")]
    [InlineData("""{"rstCode":"RB","name":" ","country":"St. Lucia"}""")]
    [InlineData("""{"rstCode":"RB","name":"Bay Resort"}""")]
    [InlineData("""{"rstCode":"RB","name":"Bay Resort","country":""}""")]
    public void TryRead_when_an_object_is_not_a_whole_resort_passes_it_over(string other)
    {
        var page = CatalogPages.Page
        (
            other,
            """{"rstCode":"RA","name":"Bay Resort","country":"St. Lucia"}""",
            """{"resortCode":"RA","gateway":"UVF"}"""
        );

        Assert.True(ResortListReader.TryRead(page, out var snapshot, out _));
        Assert.Equal("RA", Assert.Single(snapshot.Resorts).Code);
    }



    [Fact]
    public void TryRead_when_the_page_lists_no_resorts_says_so()
    {
        Assert.False(ResortListReader.TryRead(CatalogPages.Page(CatalogPages.Gateways, CatalogPages.Airports), out var snapshot, out var error));
        Assert.Null(snapshot);
        Assert.Equal("The page lists no resorts.", error);
    }



    [Fact]
    public void TryRead_when_no_resort_has_a_gateway_says_so()
    {
        var page = CatalogPages.Page
        (
            CatalogPages.Resorts,
            """[{"resortCode":"RA","gateway":"U1F"},{"resortCode":"RB"},{"resortCode":"ZZ","gateway":"MBJ"}]"""
        );

        Assert.False(ResortListReader.TryRead(page, out var snapshot, out var error));
        Assert.Null(snapshot);
        Assert.Equal("The page lists 3 resorts and no gateway airport for any of them.", error);
    }



    [Fact]
    public void TryRead_when_the_page_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("page", () => ResortListReader.TryRead(null!, out _, out _));
    }
}
