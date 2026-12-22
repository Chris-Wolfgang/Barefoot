using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// Loads the Vacation page on the run's page the way a lookup does, and hands its markup to the
/// catalog readers (docs/API-NOTES.md, "Catalogs"; Barefoot#89). Once the resort list has filled,
/// the page data both lists are read from is in the page.
/// </summary>
internal static class CatalogPage
{
    /// <summary>
    /// Opens the page and gives its markup.
    /// </summary>
    /// <param name="page">The run's page.</param>
    /// <param name="address">The Vacation page.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The page's markup.</returns>
    /// <exception cref="BookingSiteException">The site refused the page, did not serve it, or the page gave no markup.</exception>
    /// <exception cref="TimeoutException">The page or its resort list did not load in time.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    public static async Task<string> ReadMarkupAsync(IBookingPage page, Uri address, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await VacationForm.OpenAsync(page, address, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await page.ReadAsync(ObeScripts.PageMarkup, cancellationToken).ConfigureAwait(false)
            ?? throw new BookingSiteException(AbortKind.SiteChanged, "The Vacation page gave no markup to read the catalog from.");
    }
}
