using Microsoft.Playwright;
using Wolfgang.Barefoot.Obe.Browser;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

/// <summary>
/// A headless Chromium whose every request is answered here, from pages a test hands in, so that no
/// test reaches the booking site or any other host (ADR 0017 §14). A path no test served answers
/// 404 with an empty page.
/// </summary>
/// <remarks>
/// It needs Chromium installed for the Playwright version Obe references
/// (<c>playwright.ps1 install chromium</c>, run from the test project's output folder).
/// </remarks>
public sealed class LocalPages : IAsyncLifetime
{
    /// <summary>The origin every page is served from. Requests to any other host are answered the same way.</summary>
    public static readonly Uri Origin = new("https://booking.example.com/");

    /// <summary>
    /// How long a gesture may take here: long enough for a busy machine running every test project at
    /// once. A test of a gesture that cannot finish wraps the page with a short limit of its own.
    /// </summary>
    public static readonly TimeSpan ActionTimeout = TimeSpan.FromSeconds(10);

    /// <summary>How long a page served slowly takes to answer.</summary>
    public static readonly TimeSpan SlowAnswer = TimeSpan.FromSeconds(3);

    private readonly Dictionary<string, string> _pages = new(StringComparer.Ordinal);

    private readonly HashSet<string> _slow = new(StringComparer.Ordinal);

    /// <summary>
    /// The browser, once <see cref="InitializeAsync"/> has started it.
    /// </summary>
    public BookingBrowser Browser { get; private set; } = null!;



    /// <summary>
    /// The address of a path on <see cref="Origin"/>.
    /// </summary>
    /// <param name="path">The path, for example <c>/room/</c>.</param>
    /// <returns>The address.</returns>
    public static Uri At(string path) => new(Origin, path);



    /// <summary>
    /// Serves a page at a path, replacing what was served there before.
    /// </summary>
    /// <param name="path">The path, for example <c>/room/</c>.</param>
    /// <param name="html">The page.</param>
    public void Serve(string path, string html) => _pages[path] = html;



    /// <summary>
    /// Serves a page at a path that answers only after <see cref="SlowAnswer"/>.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="html">The page.</param>
    public void ServeSlowly(string path, string html)
    {
        Serve(path, html);
        _slow.Add(path);
    }



    /// <inheritdoc/>
    public async Task InitializeAsync()
    {
        Browser = await BookingBrowser.LaunchAsync(new BrowserOptions(Headless: true) { ActionTimeout = ActionTimeout }, AnswerEveryRequestAsync, CancellationToken.None);
    }



    /// <inheritdoc/>
    public async Task DisposeAsync()
    {
        await Browser.DisposeAsync();
    }



    private Task AnswerEveryRequestAsync(IBrowserContext visit) =>
        visit.RouteAsync("**/*", AnswerAsync);



    private async Task AnswerAsync(IRoute route)
    {
        var path = new Uri(route.Request.Url).AbsolutePath;
        var served = _pages.TryGetValue(path, out var html);

        if (_slow.Contains(path))
        {
            await Task.Delay(SlowAnswer);
        }

        await route.FulfillAsync
        (
            new RouteFulfillOptions
            {
                Status = served ? 200 : 404,
                ContentType = "text/html",
                Body = served ? html : string.Empty,
            }
        );
    }
}
