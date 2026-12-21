using Microsoft.Playwright;

namespace Wolfgang.Barefoot.Obe.Browser;

/// <summary>
/// The one Chromium a run uses, with one page that every lookup of the run reuses (DESIGN §3;
/// Barefoot#86). It is started once, hands out its page, opens a fresh one when the page has
/// closed or crashed, and closes the browser when disposed.
/// </summary>
/// <remarks>
/// It is not safe for two lookups at once, which the scraper never runs. Chromium is not part of
/// the build: it is installed once on the machine with the <c>playwright.ps1 install chromium</c>
/// script the build puts beside the scraper.
/// </remarks>
public sealed class BookingBrowser : IAsyncDisposable
{
    /// <summary>The width of the window, wide enough for the site's desktop layout.</summary>
    internal const int WindowWidth = 1366;

    /// <summary>The height of the window.</summary>
    internal const int WindowHeight = 900;

    private readonly IPlaywright _playwright;
    private readonly IBrowser _browser;
    private readonly BrowserOptions _options;
    private readonly Func<IBrowserContext, Task> _prepare;
    private IBrowserContext? _visit;
    private PlaywrightBookingPage? _page;
    private bool _disposed;



    private BookingBrowser(IPlaywright playwright, IBrowser browser, BrowserOptions options, Func<IBrowserContext, Task> prepare)
    {
        _playwright = playwright;
        _browser = browser;
        _options = options;
        _prepare = prepare;
    }



    /// <summary>
    /// Starts Chromium.
    /// </summary>
    /// <param name="options">How to start it.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The browser.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The action timeout is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="PlaywrightException">Chromium could not be started, for example because it is not installed.</exception>
    public static Task<BookingBrowser> LaunchAsync(BrowserOptions options, CancellationToken cancellationToken) =>
        LaunchAsync(options, static _ => Task.CompletedTask, cancellationToken);



    /// <summary>
    /// Starts Chromium, and lets a test prepare every visit before its page opens, for example to
    /// answer every request with a page of its own so that the site is never reached.
    /// </summary>
    /// <param name="options">How to start it.</param>
    /// <param name="prepare">Called with each new visit before its page opens.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The browser.</returns>
    internal static async Task<BookingBrowser> LaunchAsync
    (
        BrowserOptions options,
        Func<IBrowserContext, Task> prepare,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(prepare);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.ActionTimeout, TimeSpan.Zero);

        cancellationToken.ThrowIfCancellationRequested();

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var playwright = await Playwright.CreateAsync().ConfigureAwait(false);

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            var browser = await playwright
                .Chromium
                .LaunchAsync(new BrowserTypeLaunchOptions { Headless = options.Headless, ExecutablePath = options.ExecutablePath })
                .ConfigureAwait(false);

            return new BookingBrowser(playwright, browser, options, prepare);
        }
        catch
        {
            // A failed launch, such as Chromium not being installed, must not leave the driver running.
            // Stryker disable once Statement : a driver process left running is not something a test can see.
            playwright.Dispose();
            throw;
        }
    }



    /// <summary>
    /// The page lookups run on: the same page each time, or a new visit when the last page has
    /// closed or crashed.
    /// </summary>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The page.</returns>
    /// <exception cref="ObjectDisposedException">The browser has been closed.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    public async Task<IBookingPage> PageAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        cancellationToken.ThrowIfCancellationRequested();

        if (_page is { Page.IsClosed: false } page)
        {
            return page;
        }

        // Stryker disable once Statement,Boolean : the visit whose page closed only holds memory, which a test cannot see; and ConfigureAwait changes nothing a test can see.
        await CloseVisitAsync().ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var visit = await _browser
            .NewContextAsync
            (
                new BrowserNewContextOptions { ViewportSize = new ViewportSize { Width = WindowWidth, Height = WindowHeight } }
            )
            .ConfigureAwait(false);
        _visit = visit;

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await _prepare(visit).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        _page = new PlaywrightBookingPage(await visit.NewPageAsync().ConfigureAwait(false), _options.ActionTimeout);

        return _page;
    }



    /// <summary>
    /// Closes the page and the browser. Closing twice does nothing.
    /// </summary>
    /// <returns>A task that completes when the browser has closed.</returns>
    public async ValueTask DisposeAsync()
    {
        // Stryker disable once Block,Statement : closing a closed browser again does nothing a test can see; returning early only saves the calls.
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await CloseVisitAsync().ConfigureAwait(false);
            await _browser.CloseAsync().ConfigureAwait(false);
        }
        finally
        {
            // Stryker disable once Statement,Boolean : the browser has closed above; disposing it and the driver frees what a test cannot see.
            await _browser.DisposeAsync().ConfigureAwait(false);
            // Stryker disable once Statement : as above.
            _playwright.Dispose();
        }
    }



    private async Task CloseVisitAsync()
    {
        var visit = _visit;
        _visit = null;
        _page = null;

        if (visit is not null)
        {
            // Stryker disable once Statement,Boolean : closing the visit frees what a test cannot see once the browser closes; and ConfigureAwait changes nothing a test can see.
            await visit.CloseAsync().ConfigureAwait(false);
        }
    }
}
