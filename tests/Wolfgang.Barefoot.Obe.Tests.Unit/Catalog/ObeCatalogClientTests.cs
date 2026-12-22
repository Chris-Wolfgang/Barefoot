using System.Runtime.CompilerServices;
using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// One load of the Vacation page gives both lists, and a page either list cannot be read from gives
/// neither (docs/API-NOTES.md, "Catalogs"; Barefoot#89).
/// </summary>
public sealed class ObeCatalogClientTests
{
    private static readonly Uri VacationPage = new("https://booking.example.com/vacation");



    [Fact]
    public async Task ReadAsync_when_the_page_reads_gives_the_airports_and_the_resorts()
    {
        using var stop = new CancellationTokenSource();
        var loads = new List<(Uri Address, CancellationToken Token)>();
        var client = new ObeCatalogClient
        (
            (address, token) =>
            {
                loads.Add((address, token));
                return Task.FromResult(CatalogPages.Vacation());
            }
        );

        var catalog = await client.ReadAsync(VacationPage, stop.Token);

        Assert.Equal((VacationPage, stop.Token), Assert.Single(loads));
        Assert.Equal(["PHL", "UVF", "MBJ"], catalog.Airports.Airports.Select(airport => airport.Code));
        Assert.Equal(["RA", "RB", "RC"], catalog.Resorts.Resorts.Select(resort => resort.Code));
    }



    [Fact]
    public async Task ReadAsync_when_the_airports_do_not_read_throws_and_says_why()
    {
        var client = new ObeCatalogClient((_, _) => Task.FromResult(CatalogPages.Page(CatalogPages.Resorts, CatalogPages.Gateways)));

        var thrown = await Assert.ThrowsAsync<InvalidDataException>(() => client.ReadAsync(VacationPage, CancellationToken.None));

        Assert.Equal("The airport list could not be read: The page lists no airports.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_resorts_do_not_read_throws_and_says_why()
    {
        var client = new ObeCatalogClient((_, _) => Task.FromResult(CatalogPages.Page(CatalogPages.Airports)));

        var thrown = await Assert.ThrowsAsync<InvalidDataException>(() => client.ReadAsync(VacationPage, CancellationToken.None));

        Assert.Equal("The resort list could not be read: The page lists no resorts.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_already_cancelled_loads_nothing()
    {
        var loads = new StrongBox<int>(0);
        var client = new ObeCatalogClient
        (
            (_, _) =>
            {
                loads.Value++;
                return Task.FromResult(CatalogPages.Vacation());
            }
        );

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.ReadAsync(VacationPage, new CancellationToken(canceled: true)));
        var loadsWhenCancelled = loads.Value;
        await client.ReadAsync(VacationPage, CancellationToken.None);

        Assert.Equal(0, loadsWhenCancelled);
        Assert.Equal(1, loads.Value);
    }



    [Fact]
    public async Task ReadAsync_when_the_page_is_null_throws()
    {
        var client = new ObeCatalogClient((_, _) => Task.FromResult(CatalogPages.Vacation()));

        await Assert.ThrowsAsync<ArgumentNullException>("vacationPage", () => client.ReadAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void ObeCatalogClient_when_given_no_way_to_load_a_page_throws()
    {
        Assert.Throws<ArgumentNullException>("readMarkup", () => new ObeCatalogClient(null!));
    }



    [Fact]
    public void PlaywrightCatalogPage_when_given_no_browser_throws()
    {
        Assert.Throws<ArgumentNullException>("browser", () => new PlaywrightCatalogPage(null!));
    }
}
