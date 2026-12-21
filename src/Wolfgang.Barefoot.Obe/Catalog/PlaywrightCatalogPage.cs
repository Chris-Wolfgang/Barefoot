using Microsoft.Playwright;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Catalog;

// Stryker disable all : this drives a real Chromium, which no unit test starts; what it hands on is read and tested in ObeCatalogClient.
/// <summary>
/// Loads a page of the booking site in Chromium and gives its markup once the resort list on the
/// Vacation form has filled, by which time the page data is in the page (docs/API-NOTES.md,
/// "Catalogs"; Barefoot#89). It opens one page, and closes it whatever happens.
/// </summary>
public sealed class PlaywrightCatalogPage
{
    /// <summary>
    /// Whether the resort list has filled. The list has one option before it fills.
    /// </summary>
    internal const string ResortListFilled = "() => (document.querySelector(\"" + ObeSelectors.ResortSelect + "\")?.options.length ?? 0) > 5";

    private readonly IBrowser _browser;

    private readonly float _timeoutMilliseconds;



    /// <summary>
    /// Makes the page reader.
    /// </summary>
    /// <param name="browser">The browser to open the page in.</param>
    /// <param name="timeout">How long loading the page, and then waiting for the resort list, may each take.</param>
    /// <exception cref="ArgumentNullException"><paramref name="browser"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="timeout"/> is not positive.</exception>
    public PlaywrightCatalogPage(IBrowser browser, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(browser);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        _browser = browser;
        _timeoutMilliseconds = (float)timeout.TotalMilliseconds;
    }



    /// <summary>
    /// Makes the page reader with a time limit of 30 seconds.
    /// </summary>
    /// <param name="browser">The browser to open the page in.</param>
    /// <exception cref="ArgumentNullException"><paramref name="browser"/> is <see langword="null"/>.</exception>
    public PlaywrightCatalogPage(IBrowser browser)
        : this(browser, TimeSpan.FromSeconds(30))
    {
    }



    /// <summary>
    /// Loads a page and gives its markup.
    /// </summary>
    /// <param name="address">The page.</param>
    /// <param name="cancellationToken">Stops the read between its steps.</param>
    /// <returns>The page's markup.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="address"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <exception cref="PlaywrightException">The page did not load, or it or the resort list took longer than the time limit.</exception>
    public async Task<string> ReadMarkupAsync(Uri address, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);

        cancellationToken.ThrowIfCancellationRequested();

        var page = await _browser
            .NewPageAsync()
            .ConfigureAwait(false);

        try
        {
            await page
                .GotoAsync(address.AbsoluteUri, new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = _timeoutMilliseconds })
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            await page
                .WaitForFunctionAsync(ResortListFilled, null, new PageWaitForFunctionOptions { Timeout = _timeoutMilliseconds })
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            return await page
                .ContentAsync()
                .ConfigureAwait(false);
        }
        finally
        {
            await page
                .CloseAsync()
                .ConfigureAwait(false);
        }
    }
}
