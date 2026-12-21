using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// The airports are read from the page data, and a page that does not carry them whole is refused
/// (docs/API-NOTES.md, "Catalogs"; Barefoot#89).
/// </summary>
public sealed class AirportListReaderTests
{
    [Fact]
    public void TryRead_when_the_page_lists_airports_reads_them_in_page_order()
    {
        Assert.True(AirportListReader.TryRead(CatalogPages.Vacation(), out var snapshot, out var error));
        Assert.Null(error);
        Assert.Equal
        (
            [
                new AirportSnapshotEntry("PHL", "Philadelphia Intl", "Philadelphia", "PA", "United States"),
                new AirportSnapshotEntry("UVF", "Hewanorra Intl", "Vieux Fort", State: null, "St. Lucia"),
                new AirportSnapshotEntry("MBJ", "Sangster Intl", "Montego Bay", State: null, "Jamaica"),
            ],
            snapshot.Airports
        );
    }



    [Theory]
    [InlineData("""{"airportName":"Other","city":"Other","country":"Other"}""")]
    [InlineData("""{"gateway":"phl","airportName":"Other","city":"Other","country":"Other"}""")]
    [InlineData("""{"gateway":"MIA","resortCode":"RA","airportName":"Other","city":"Other","country":"Other"}""")]
    [InlineData("""{"gateway":"MIA","airportName":" ","city":"Other","country":"Other"}""")]
    [InlineData("""{"gateway":"PHL","airportName":"Other","city":"Other","country":"Other"}""")]
    public void TryRead_when_an_object_is_not_a_new_airport_passes_it_over(string other)
    {
        var page = CatalogPages.Page
        (
            """{"gateway":"PHL","airportName":"Philadelphia Intl","city":"Philadelphia","country":"United States"}""",
            other
        );

        Assert.True(AirportListReader.TryRead(page, out var snapshot, out _));
        Assert.Equal
        (
            new AirportSnapshotEntry("PHL", "Philadelphia Intl", "Philadelphia", State: null, "United States"),
            Assert.Single(snapshot.Airports)
        );
    }



    [Theory]
    [InlineData("""{"gateway":"MIA","airportName":"Miami Intl","country":"United States"}""", "The airport MIA has no city.")]
    [InlineData("""{"gateway":"MIA","airportName":"Miami Intl","city":" ","country":"United States"}""", "The airport MIA has no city.")]
    [InlineData("""{"gateway":"MIA","airportName":"Miami Intl","city":"Miami"}""", "The airport MIA has no country.")]
    [InlineData("""{"gateway":"MIA","airportName":"Miami Intl","city":"Miami","country":""}""", "The airport MIA has no country.")]
    public void TryRead_when_an_airport_lacks_its_place_says_which(string airport, string expected)
    {
        var page = CatalogPages.Page(CatalogPages.Airports, airport);

        Assert.False(AirportListReader.TryRead(page, out var snapshot, out var error));
        Assert.Null(snapshot);
        Assert.Equal(expected, error);
    }



    [Fact]
    public void TryRead_when_the_page_lists_no_airports_says_so()
    {
        Assert.False(AirportListReader.TryRead(CatalogPages.Page(CatalogPages.Resorts, CatalogPages.Gateways), out var snapshot, out var error));
        Assert.Null(snapshot);
        Assert.Equal("The page lists no airports.", error);
    }



    [Fact]
    public void TryRead_when_the_page_is_null_throws()
    {
        Assert.Throws<ArgumentNullException>("page", () => AirportListReader.TryRead(null!, out _, out _));
    }
}
