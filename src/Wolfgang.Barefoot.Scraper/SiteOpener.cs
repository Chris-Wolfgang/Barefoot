using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// Opens the booking site for a verb: in Chromium in <c>bf-scraper</c> itself, with what a test writes in
/// its tests.
/// </summary>
/// <param name="headed">
/// Whether Chromium shows its window. Headless is the default; the site was once seen not to follow
/// one of its links without a window (docs/API-NOTES.md), so a first run is best watched.
/// </param>
/// <param name="cancellationToken">The operator's stop.</param>
/// <returns>The site, which whoever opened it closes.</returns>
internal delegate Task<ILookupSite> SiteOpener(bool headed, CancellationToken cancellationToken);
