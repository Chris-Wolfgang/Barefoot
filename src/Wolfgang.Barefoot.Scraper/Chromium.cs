namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// What <c>bf-scraper</c> says when Chromium fails, which is most often because it is not installed
/// on the machine yet.
/// </summary>
internal static class Chromium
{
    /// <summary>
    /// The script, beside <c>bf-scraper</c>, that installs the Chromium its Playwright version drives.
    /// </summary>
    internal static string InstallScript => Path.Combine(AppContext.BaseDirectory, "playwright.ps1");



    /// <summary>
    /// The line that says what failed, the first line of Playwright's reason, and how to install
    /// Chromium.
    /// </summary>
    /// <param name="failed">What failed and what was therefore not done.</param>
    /// <param name="reason">Playwright's message.</param>
    internal static string Failed(string failed, string reason)
    {
        var firstLine = reason
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        return $"{failed}: {firstLine} If Chromium is not installed, install it once with: pwsh \"{InstallScript}\" install chromium";
    }
}
