using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Catalog;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Rooms;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe;

/// <summary>
/// The booking site in Chromium (DESIGN §3): each lookup walks the site's form on the run's one
/// page and reads what it shows with Obe's readers.
/// </summary>
/// <remarks>
/// <para>
/// Each call is one attempt. The pacing, the retries and the breaker belong to the run loop of
/// <c>bf-scraper</c>, which takes their values from the run (ADR 0003, ADR 0011), so they happen in
/// one layer only.
/// </para>
/// <para>
/// A lookup ends in one of four ways: read (the rooms, or the round trips, in page order); not
/// available, when the site does not offer what was asked, such as a resort it no longer lists
/// (ADR 0017 §9); a result with an error, for a claim the site cannot be asked yet, before the page
/// is touched; or an exception, when the page did not load or does not look as expected
/// (Barefoot#85). An exception is the run loop's to retry and to report; use
/// <see cref="FailureKinds.Of"/> to tell its kind.
/// </para>
/// <para>It is not safe for two lookups at once, which the scraper never runs.</para>
/// </remarks>
public sealed class BookingSite : ILookupSite, IAsyncDisposable
{
    private readonly Func<CancellationToken, Task<IBookingPage>> _page;
    private readonly IAsyncDisposable? _owned;
    private readonly Uri _vacationPage;



    /// <summary>
    /// Creates a site on pages from <paramref name="page"/>.
    /// </summary>
    /// <param name="page">Hands out the page each lookup runs on.</param>
    /// <param name="owned">What closes with the site, such as the browser, or <see langword="null"/>.</param>
    /// <param name="vacationPage">The address of the Vacation form.</param>
    internal BookingSite(Func<CancellationToken, Task<IBookingPage>> page, IAsyncDisposable? owned, Uri vacationPage)
    {
        _page = page;
        _owned = owned;
        _vacationPage = vacationPage;
    }



    /// <summary>
    /// Starts Chromium for a run.
    /// </summary>
    /// <param name="browser">How to start the browser.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The site, which closes the browser when disposed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="browser"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The action timeout is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="Microsoft.Playwright.PlaywrightException">Chromium could not be started, for example because it is not installed.</exception>
    public static async Task<BookingSite> OpenAsync(BrowserOptions browser, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var opened = await BookingBrowser.LaunchAsync(browser, cancellationToken).ConfigureAwait(false);

        return new BookingSite(opened.PageAsync, opened, ObeSelectors.VacationPage);
    }



    /// <summary>
    /// Looks up every room the site offers for a stay, in one attempt.
    /// </summary>
    /// <param name="lookup">The claimed lookup.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// The result to post. A claim the site cannot be asked yet fails before the page is touched:
    /// a code or date that does not check out (Barefoot#85), or guests other than two adults,
    /// because how the site's form chooses guests has not been captured (docs/API-NOTES.md, open
    /// point 3).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="lookup"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="BookingSiteException">The page does not look as expected; the run loop retries and reports it.</exception>
    /// <exception cref="TimeoutException">A wait on the page ran out of time; the run loop retries and reports it.</exception>
    /// <exception cref="Microsoft.Playwright.PlaywrightException">The browser failed, for example a page that did not load; the run loop retries and reports it.</exception>
    public async Task<RoomsResult> LookUpRoomsAsync(ClaimedLookup lookup, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : RoomLookupResults.Refused throws the same ArgumentNullException for lookup, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(lookup);

        if (RoomLookupResults.Refused(lookup) is { } refused)
        {
            return refused;
        }

        if (SiteLimits.Guests(lookup.AdultCount, lookup.ChildCount, lookup.InfantCount) is { } guests)
        {
            return new RoomsResult(lookup.Attempt, Rooms: null, guests);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await _page(cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await ReadRoomsAsync(page, lookup, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Looks up every round trip the site offers from a departure airport to a resort's gateway,
    /// reached through the cheapest available room (docs/API-NOTES.md, "Reaching the Flights step"),
    /// in one attempt.
    /// </summary>
    /// <param name="flightSet">The claimed flight set.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>
    /// The result to post. It is not available when the site does not list the resort or every
    /// room is sold out, since no room then leads to the flights. A claim the site cannot be asked
    /// yet fails before the page is touched: a code or date that does not check out, guests other
    /// than two adults, or a cabin other than economy, because where the site's form chooses a cabin
    /// has not been captured (docs/API-NOTES.md, open point 4).
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="flightSet"/> is <see langword="null"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="BookingSiteException">The page does not look as expected; the run loop retries and reports it.</exception>
    /// <exception cref="TimeoutException">A wait on the page ran out of time; the run loop retries and reports it.</exception>
    /// <exception cref="Microsoft.Playwright.PlaywrightException">The browser failed, for example a page that did not load; the run loop retries and reports it.</exception>
    public async Task<FlightsResult> LookUpFlightsAsync(ClaimedFlightSet flightSet, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : FlightLookupResults.Refused throws the same ArgumentNullException for flightSet, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(flightSet);

        if (FlightLookupResults.Refused(flightSet) is { } refused)
        {
            return refused;
        }

        var limit = SiteLimits.Guests(flightSet.AdultCount, flightSet.ChildCount, flightSet.InfantCount)
            ?? SiteLimits.CabinError(flightSet.Cabin);

        if (limit is not null)
        {
            return new FlightsResult(flightSet.Attempt, Options: null, limit);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await _page(cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await ReadFlightsAsync(page, flightSet, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Reads the airport and resort lists from one load of the Vacation page, on the same page the
    /// lookups use (docs/API-NOTES.md, "Catalogs"; Barefoot#89). Post the airports first.
    /// </summary>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The airports and the resorts.</returns>
    /// <exception cref="BookingSiteException">The site refused the page, did not serve it, or the page gave no markup.</exception>
    /// <exception cref="TimeoutException">The page or its resort list did not load in time.</exception>
    /// <exception cref="InvalidDataException">Either list could not be read from the page; nothing should be posted.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    public async Task<CatalogSnapshots> ReadCatalogAsync(CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var page = await _page(cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await new ObeCatalogClient((address, token) => CatalogPage.ReadMarkupAsync(page, address, token))
            .ReadAsync(_vacationPage, cancellationToken)
            .ConfigureAwait(false);
    }



    /// <summary>
    /// Closes the browser.
    /// </summary>
    /// <returns>A task that completes when the browser has closed.</returns>
    // Stryker disable once NullCoalescing : a browser left open is not something a test can see.
    public ValueTask DisposeAsync() => _owned?.DisposeAsync() ?? ValueTask.CompletedTask;



    private async Task<RoomsResult> ReadRoomsAsync(IBookingPage page, ClaimedLookup lookup, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var rooms = await ReachRoomsAsync(page, lookup.ResortCode, lookup.CheckIn, lookup.CheckOut, departureCode: null, cancellationToken).ConfigureAwait(false);

        return rooms is null
            ? new RoomsResult(lookup.Attempt, Rooms: null, Error: null, SiteLimits.NotListed(lookup.ResortCode))
            : new RoomsResult(lookup.Attempt, rooms, Error: null);
    }



    private async Task<FlightsResult> ReadFlightsAsync(IBookingPage page, ClaimedFlightSet flightSet, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var rooms = await ReachRoomsAsync
            (
                page,
                flightSet.ResortCode,
                flightSet.DepartDate,
                flightSet.ReturnDate,
                flightSet.DepartureAirportCode,
                cancellationToken
            )
            .ConfigureAwait(false);

        if (rooms is null)
        {
            return new FlightsResult(flightSet.Attempt, Options: null, Error: null, SiteLimits.NotListed(flightSet.ResortCode));
        }

        if (RoomListReader.RoomToReachFlights(rooms) is not { } room)
        {
            return new FlightsResult(flightSet.Attempt, Options: null, Error: null, SiteLimits.NoRoomToReachFlights(flightSet.ResortCode));
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await FlightStep.ReachAsync(page, room.CategoryCode, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var options = await FlightStep
            .ReadAsync(page, flightSet.DepartureAirportCode, flightSet.GatewayAirportCode, room.CategoryCode, cancellationToken)
            .ConfigureAwait(false);

        return new FlightsResult(flightSet.Attempt, options, Error: null);
    }



    /// <summary>
    /// Fills in the Vacation form and reads the Room step, or answers <see langword="null"/> when
    /// the form does not list the resort.
    /// </summary>
    private async Task<IReadOnlyList<ScrapedRoom>?> ReachRoomsAsync
    (
        IBookingPage page,
        string resortCode,
        DateOnly checkIn,
        DateOnly checkOut,
        string? departureCode,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await VacationForm.OpenAsync(page, _vacationPage, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!await VacationForm.ChooseResortAsync(page, resortCode, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await VacationForm.ChooseDatesAsync(page, checkIn, checkOut, cancellationToken).ConfigureAwait(false);

        if (departureCode is null)
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await VacationForm.DeclineFlightsAsync(page, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await FlightStep.ChooseFlightsFromAsync(page, departureCode, cancellationToken).ConfigureAwait(false);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await VacationForm.ContinueAsync(page, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        return await RoomStep.ReadAsync(page, cancellationToken).ConfigureAwait(false);
    }
}
