using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// Opens the booking site and reads its airport and resort lists: in Chromium in <c>bf-scraper</c>
/// itself, with what a test writes in its tests.
/// </summary>
/// <param name="headed">Whether Chromium shows its window. Headless is the default.</param>
/// <param name="cancellationToken">The operator's stop.</param>
/// <returns>The airports and the resorts.</returns>
internal delegate Task<CatalogSnapshots> CatalogReader(bool headed, CancellationToken cancellationToken);
