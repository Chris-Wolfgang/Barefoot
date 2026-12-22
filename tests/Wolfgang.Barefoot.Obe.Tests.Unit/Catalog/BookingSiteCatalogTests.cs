using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Catalog;

/// <summary>
/// The catalog is read on the run's page, opened the way a lookup opens the Vacation form, on a
/// page with no browser behind it.
/// </summary>
public sealed class BookingSiteCatalogTests
{
    private static readonly Uri Form = new("https://booking.example.com/vacation/");



    [Fact]
    public async Task ReadCatalogAsync_when_the_page_loads_reads_both_lists_from_one_load()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.PageMarkup, CatalogPages.Vacation());
        await using var site = Site(page);

        var catalog = await site.ReadCatalogAsync(CancellationToken.None);

        Assert.Equal(["PHL", "UVF", "MBJ"], catalog.Airports.Airports.Select(airport => airport.Code));
        Assert.Equal(["RA", "RB", "RC"], catalog.Resorts.Resorts.Select(resort => resort.Code));
        Assert.Equal(1, page.Gestures.Count(gesture => string.Equals(gesture, "go /vacation/", StringComparison.Ordinal)));
        Assert.Contains("wait-script the resort list", page.Gestures);
    }



    [Fact]
    public async Task ReadCatalogAsync_when_the_page_gives_no_markup_throws_as_page_changed()
    {
        var page = new ScriptedBookingPage();
        await using var site = Site(page);

        var failure = await Assert.ThrowsAsync<BookingSiteException>(() => site.ReadCatalogAsync(CancellationToken.None));

        Assert.Equal("The Vacation page gave no markup to read the catalog from.", failure.Message);
        Assert.Equal(AbortKind.SiteChanged, failure.Kind);
    }



    [Fact]
    public async Task ReadCatalogAsync_when_the_page_is_not_the_one_expected_throws_and_says_which_list()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.PageMarkup, "<html><body></body></html>");
        await using var site = Site(page);

        var failure = await Assert.ThrowsAsync<InvalidDataException>(() => site.ReadCatalogAsync(CancellationToken.None));

        Assert.StartsWith("The airport list could not be read", failure.Message, StringComparison.Ordinal);
    }



    private static BookingSite Site(ScriptedBookingPage page) =>
        new
        (
            _ => Task.FromResult<IBookingPage>(page),
            owned: null,
            Form
        );
}
