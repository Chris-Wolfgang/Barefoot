using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Text;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// The way from the Room step to the Flights step and the reading of its round trips
/// (docs/API-NOTES.md, "Reaching the Flights step", "Itinerary cards"). Anything that is not there,
/// or that does not read through <see cref="ItineraryListReader"/>, is a
/// <see cref="BookingSiteException"/>, never "no flights".
/// </summary>
internal static class FlightStep
{
    /// <summary>How long the room-details page may take to open.</summary>
    internal static readonly TimeSpan RoomDetailsLimit = TimeSpan.FromSeconds(20);

    /// <summary>How long the Flights step may take to open.</summary>
    internal static readonly TimeSpan FlightsLimit = TimeSpan.FromSeconds(40);

    /// <summary>How long the round trips, and then their legs, may take to show.</summary>
    internal static readonly TimeSpan ListLimit = TimeSpan.FromSeconds(45);

    /// <summary>The pause after the round trips show, and again after their legs are opened.</summary>
    internal static readonly TimeSpan ListSettle = TimeSpan.FromSeconds(3);

    /// <summary>The pause after typing the departure airport, while the site's suggestions load.</summary>
    internal static readonly TimeSpan SuggestionSettle = TimeSpan.FromMilliseconds(1800);



    /// <summary>
    /// Chooses flights from a departure airport on the Vacation form.
    /// </summary>
    /// <param name="page">The page, on the Vacation form.</param>
    /// <param name="airportCode">The departure airport's code, already checked by <see cref="ClaimChecks"/>.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the airport is chosen.</returns>
    /// <exception cref="BookingSiteException">A control is missing, or the site does not suggest the airport.</exception>
    public static async Task ChooseFlightsFromAsync(IBookingPage page, string airportCode, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!await page.ClickAsync(ObeSelectors.YesFlightsChoice, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException("The Vacation form has no choice to include flights.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(VacationForm.Settle, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!await page.TypeAsync(ObeSelectors.DepartureGatewayInput, airportCode, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException("The Vacation form has no departure airport field.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(SuggestionSettle, cancellationToken).ConfigureAwait(false);

        var option = ObeSelectors.AirportOption(airportCode);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var suggestion = await page.ReadAsync(ObeScripts.TextOfVisible(option), cancellationToken).ConfigureAwait(false);

        // Only the airport asked for: another airport's fares would be stored under this one.
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!FormText.IsSuggestionFor(suggestion, airportCode)
            || !await page.ClickAsync(option, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException($"The site does not suggest the departure airport {airportCode}.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(VacationForm.Settle, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Goes from the Room step to the Flights step through a room's details.
    /// </summary>
    /// <param name="page">The page, on the Room step.</param>
    /// <param name="roomCategoryCode">The room to go through, one of the rooms read.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the round trips have loaded.</returns>
    /// <exception cref="BookingSiteException">A step is missing.</exception>
    /// <exception cref="TimeoutException">A step did not load in time.</exception>
    public static async Task ReachAsync(IBookingPage page, string roomCategoryCode, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var marked = await page.ReadAsync(ObeScripts.MarkRoomDetails(roomCategoryCode), cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!string.Equals(marked, ObeScripts.Marked, StringComparison.Ordinal)
            || !await page.ClickAsync(ObeSelectors.MarkedRoomDetails, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException($"The room {roomCategoryCode} has no Room Details button.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.WaitForAddressAsync("the room details", ObeSelectors.RoomDetailsAddress, RoomDetailsLimit, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see; whether the click is forced is pinned by the gestures the tests compare.
        if (!await page.ClickAsync(ObeSelectors.SelectRoomAndContinue, force: true, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException("The room details have no button to select the room and continue.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.WaitForAddressAsync("the Flights step", ObeSelectors.FlightsAddress, FlightsLimit, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.WaitForScriptAsync("the round trips", ObeScripts.ItinerariesLoaded, ListLimit, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(ListSettle, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Opens every round trip's legs and reads the Flights step.
    /// </summary>
    /// <param name="page">The page, on the Flights step.</param>
    /// <param name="departureCode">The departure airport asked for.</param>
    /// <param name="gatewayCode">The gateway airport asked for.</param>
    /// <param name="roomCategoryCode">The room chosen to reach the step.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>Every round trip, in page order.</returns>
    /// <exception cref="BookingSiteException">The Flights step does not read.</exception>
    /// <exception cref="TimeoutException">The legs did not show in time.</exception>
    public static async Task<IReadOnlyList<ScrapedItinerary>> ReadAsync
    (
        IBookingPage page,
        string departureCode,
        string gatewayCode,
        string roomCategoryCode,
        CancellationToken cancellationToken
    )
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (await page.CountAsync(ObeSelectors.ItineraryCards, cancellationToken).ConfigureAwait(false) > 0)
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            if (await page.ReadAsync(ObeScripts.OpenItineraries, cancellationToken).ConfigureAwait(false) is null)
            {
                throw new BookingSiteException("The round trips could not be opened to show their legs.");
            }

            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await page.WaitForSelectorAsync("the legs of the round trips", ObeSelectors.Leg, ListLimit, cancellationToken).ConfigureAwait(false);
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await page.PauseAsync(ListSettle, cancellationToken).ConfigureAwait(false);
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var json = await page.ReadAsync(ObeScripts.Itineraries, cancellationToken).ConfigureAwait(false);
        var texts = PageJson.Read<ItineraryListTexts>(json, "the round trips");

        if (!ItineraryListReader.TryRead(texts, departureCode, gatewayCode, roomCategoryCode, out var itineraries, out var error))
        {
            throw new BookingSiteException($"The Flights step does not read. {error}");
        }

        return itineraries;
    }
}
