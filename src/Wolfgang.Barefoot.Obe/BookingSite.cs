using Microsoft.Playwright;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Scraping;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.Obe.Rooms;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe;

/// <summary>
/// The booking site in Chromium (DESIGN §3): each lookup walks the site's form on the run's one
/// page and reads what it shows with Obe's readers, paced, retried and counted by one breaker
/// across room and flight lookups (Barefoot#86). See <see cref="IBookingSite"/> for how a lookup
/// ends.
/// </summary>
/// <remarks>It is not safe for two lookups at once, which the scraper never runs.</remarks>
public sealed class BookingSite : IBookingSite
{
    /// <summary>How many times a failed lookup is tried again.</summary>
    public const int Retries = 2;

    /// <summary>How many lookups must fail in a row to trip the breaker.</summary>
    public const int FailuresToTrip = 5;

    private readonly Func<CancellationToken, Task<IBookingPage>> _page;
    private readonly IAsyncDisposable? _owned;
    private readonly Uri _vacationPage;
    private readonly LookupPacer _pacer;
    private readonly LookupBreaker _breaker = new(FailuresToTrip);



    /// <summary>
    /// Creates a site on pages from <paramref name="page"/>.
    /// </summary>
    /// <param name="page">Hands out the page each lookup runs on.</param>
    /// <param name="owned">What closes with the site, such as the browser, or <see langword="null"/>.</param>
    /// <param name="vacationPage">The address of the Vacation form.</param>
    /// <param name="pacer">The run's pacer.</param>
    internal BookingSite(Func<CancellationToken, Task<IBookingPage>> page, IAsyncDisposable? owned, Uri vacationPage, LookupPacer pacer)
    {
        _page = page;
        _owned = owned;
        _vacationPage = vacationPage;
        _pacer = pacer;
    }



    /// <inheritdoc/>
    public bool IsBreakerTripped => _breaker.IsTripped;



    /// <inheritdoc/>
    public AbortKind? LastFailureKind { get; private set; }



    /// <summary>
    /// Starts Chromium for a run.
    /// </summary>
    /// <param name="browser">How to start the browser.</param>
    /// <param name="settings">The politeness values the run came with.</param>
    /// <param name="clock">The clock the pauses between lookups are measured on.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The site, which closes the browser when disposed.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The delay or the jitter is negative, or the action timeout is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="PlaywrightException">Chromium could not be started, for example because it is not installed.</exception>
    public static async Task<BookingSite> OpenAsync
    (
        BrowserOptions browser,
        WorkerSettings settings,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        var pacer = new LookupPacer(settings, clock);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var opened = await BookingBrowser.LaunchAsync(browser, cancellationToken).ConfigureAwait(false);

        return new BookingSite(opened.PageAsync, opened, ObeSelectors.VacationPage, pacer);
    }



    /// <inheritdoc/>
    public Task<RoomsResult> LookUpRoomsAsync(ClaimedLookup lookup, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : RoomLookupResults.Refused throws the same ArgumentNullException for lookup, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(lookup);
        ThrowIfTripped();

        if (RoomLookupResults.Refused(lookup) is { } refused)
        {
            return Task.FromResult(refused);
        }

        if (SiteLimits.Guests(lookup.AdultCount, lookup.ChildCount, lookup.InfantCount) is { } guests)
        {
            return Task.FromResult(new RoomsResult(lookup.Attempt, Rooms: null, guests));
        }

        return RunAsync
        (
            (page, token) => ReadRoomsAsync(page, lookup, token),
            error => new RoomsResult(lookup.Attempt, Rooms: null, error),
            cancellationToken
        );
    }



    /// <inheritdoc/>
    public Task<FlightsResult> LookUpFlightsAsync(ClaimedFlightSet flightSet, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : FlightLookupResults.Refused throws the same ArgumentNullException for flightSet, so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(flightSet);
        ThrowIfTripped();

        if (FlightLookupResults.Refused(flightSet) is { } refused)
        {
            return Task.FromResult(refused);
        }

        var limit = SiteLimits.Guests(flightSet.AdultCount, flightSet.ChildCount, flightSet.InfantCount)
            ?? SiteLimits.CabinError(flightSet.Cabin);

        if (limit is not null)
        {
            return Task.FromResult(new FlightsResult(flightSet.Attempt, Options: null, limit));
        }

        return RunAsync
        (
            (page, token) => ReadFlightsAsync(page, flightSet, token),
            error => new FlightsResult(flightSet.Attempt, Options: null, error),
            cancellationToken
        );
    }



    /// <summary>
    /// Closes the browser.
    /// </summary>
    /// <returns>A task that completes when the browser has closed.</returns>
    // Stryker disable once NullCoalescing : a browser left open is not something a test can see.
    public ValueTask DisposeAsync() => _owned?.DisposeAsync() ?? ValueTask.CompletedTask;



    /// <summary>
    /// The kind of trouble a failed lookup met.
    /// </summary>
    /// <param name="exception">What the lookup threw.</param>
    /// <returns>The kind, or <see langword="null"/> when it cannot be told.</returns>
    internal static AbortKind? KindOf(Exception exception) =>
        exception switch
        {
            BookingSiteException site => site.Kind,
            TimeoutException or PlaywrightException => AbortKind.SiteNotResponding,
            _ => null,
        };



    private void ThrowIfTripped()
    {
        if (_breaker.IsTripped)
        {
            throw new InvalidOperationException("The breaker has tripped: the run must stop and wait for a resume.");
        }
    }



#pragma warning disable CA1031 // Every failure but the operator's cancellation ends as a failed lookup, which is posted.
    private async Task<T> RunAsync<T>
    (
        Func<IBookingPage, CancellationToken, Task<T>> lookup,
        Func<string, T> failed,
        CancellationToken cancellationToken
    )
    {
        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            var result = await LookupRetries
                .RunAsync
                (
                    async token => await lookup(await _page(token).ConfigureAwait(false), token).ConfigureAwait(false),
                    Retries,
                    _pacer,
                    cancellationToken
                )
                .ConfigureAwait(false);

            _breaker.LookupSucceeded();

            return result;
        }
        catch (Exception exception) when (LookupEndings.Of(exception, cancellationToken) == LookupEnding.Failed)
        {
            _breaker.LookupFailed();
            LastFailureKind = KindOf(exception);

            return failed(LookupEndings.Describe(exception));
        }
    }
#pragma warning restore CA1031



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
