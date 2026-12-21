namespace Wolfgang.Barefoot.Obe.Catalog;

/// <summary>
/// Reads the airport and resort lists from the booking site (docs/API-NOTES.md, "Catalogs";
/// Barefoot#89): it loads the Vacation page once and reads both lists from its page data.
/// </summary>
/// <remarks>
/// Loading the page is handed to a function, so that the reading can be tested without a browser;
/// <see cref="PlaywrightCatalogPage.ReadMarkupAsync"/> is the one that drives Chromium.
/// </remarks>
/// <example>
/// <code>
/// var catalog = await new ObeCatalogClient(new PlaywrightCatalogPage(browser).ReadMarkupAsync)
///     .ReadAsync(vacationPage, cancellationToken);
/// await api.RefreshAirportsAsync(catalog.Airports, cancellationToken);
/// await api.RefreshResortsAsync(catalog.Resorts, cancellationToken);
/// </code>
/// </example>
public sealed class ObeCatalogClient
{
    private readonly Func<Uri, CancellationToken, Task<string>> _readMarkup;



    /// <summary>
    /// Makes a client.
    /// </summary>
    /// <param name="readMarkup">Loads a page and gives its markup once it has loaded.</param>
    /// <exception cref="ArgumentNullException"><paramref name="readMarkup"/> is <see langword="null"/>.</exception>
    public ObeCatalogClient(Func<Uri, CancellationToken, Task<string>> readMarkup)
    {
        ArgumentNullException.ThrowIfNull(readMarkup);

        _readMarkup = readMarkup;
    }



    /// <summary>
    /// Loads the Vacation page and reads the airports and the resorts from it.
    /// </summary>
    /// <param name="vacationPage">The address of the Vacation page.</param>
    /// <param name="cancellationToken">Stops the read.</param>
    /// <returns>The airports and the resorts.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="vacationPage"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    /// <exception cref="InvalidDataException">
    /// The page is not the page this was written for: either list could not be read, and nothing
    /// should be posted from it.
    /// </exception>
    public async Task<CatalogSnapshots> ReadAsync(Uri vacationPage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(vacationPage);

        cancellationToken.ThrowIfCancellationRequested();

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var markup = await _readMarkup(vacationPage, cancellationToken).ConfigureAwait(false);

        if (!AirportListReader.TryRead(markup, out var airports, out var airportError))
        {
            throw new InvalidDataException($"The airport list could not be read: {airportError}");
        }

        if (!ResortListReader.TryRead(markup, out var resorts, out var resortError))
        {
            throw new InvalidDataException($"The resort list could not be read: {resortError}");
        }

        return new CatalogSnapshots(airports, resorts);
    }
}
