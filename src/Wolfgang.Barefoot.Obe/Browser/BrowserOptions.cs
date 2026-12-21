namespace Wolfgang.Barefoot.Obe.Browser;

/// <summary>
/// How the scraper's browser is started (DESIGN §5: headed or headless is the scraper's choice).
/// </summary>
/// <param name="Headless">
/// <see langword="true"/> to run Chromium without a window. The site was seen not to follow one of
/// its links in a browser without a window (docs/API-NOTES.md, "Reaching the Flights step"), so a
/// first run is best watched with a window.
/// </param>
public sealed record BrowserOptions(bool Headless)
{
    /// <summary>
    /// How long one gesture on the page (a click, a hover, typing, choosing an option) may take
    /// before it is an error. 15 seconds unless set.
    /// </summary>
    public TimeSpan ActionTimeout { get; init; } = TimeSpan.FromSeconds(15);



    /// <summary>
    /// The Chromium or Chrome program to run, or <see langword="null"/> (the default) for the
    /// Chromium that Playwright installed.
    /// </summary>
    public string? ExecutablePath { get; init; }
}
