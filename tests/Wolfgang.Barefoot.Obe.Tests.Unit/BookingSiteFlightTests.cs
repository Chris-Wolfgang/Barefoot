using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit;

/// <summary>
/// A flight lookup end to end on a page with no browser behind it: every way it can end.
/// </summary>
public sealed class BookingSiteFlightTests
{
    private static readonly Uri Form = new("https://booking.example.com/room/");

    private static readonly Guid Attempt = Guid.NewGuid();

    private const string AllSoldOut =
        """
        {"cards":[{"name":"Club Room","levelText":"Club Level","codeText":"CL","priceText":null,"statusText":"SOLD OUT for your dates"}],"unmatched":0}
        """;



    [Fact]
    public async Task LookUpFlightsAsync_when_the_site_shows_round_trips_returns_them()
    {
        var page = FlightStepTests.FlightPage();
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet(), CancellationToken.None);

        Assert.Equal(Attempt, result.Attempt);
        var itinerary = Assert.Single(result.Options!);
        Assert.Equal("RP", itinerary.RoomCategoryCode);
        Assert.Null(result.Error);
        Assert.Null(result.NotAvailable);
        Assert.Contains($"type {ObeSelectors.DepartureGatewayInput}=PHL", page.Gestures);
        Assert.Contains($"hover {ObeSelectors.CalendarCell(new DateOnly(2026, 8, 14))}", page.Gestures);
        Assert.DoesNotContain($"click {ObeSelectors.NoFlightsChoice}", page.Gestures);
        Assert.Equal
        (
            [$"click {ObeSelectors.ContinueButton}", $"wait {ObeSelectors.RoomListReady}", $"click {ObeSelectors.MarkedRoomDetails}"],
            page.Gestures.SkipWhile(gesture => !gesture.StartsWith("click " + ObeSelectors.ContinueButton, StringComparison.Ordinal)).Take(3)
        );
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_the_site_does_not_list_the_resort_returns_not_available()
    {
        var page = FlightStepTests.FlightPage();
        page.Missing.Add(ObeSelectors.ResortOption("SLU"));
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet(), CancellationToken.None);

        Assert.Equal("The booking site does not list the resort SLU.", result.NotAvailable);
        Assert.Null(result.Options);
        Assert.Null(result.Error);
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_every_room_is_sold_out_returns_not_available_without_leaving_the_room_step()
    {
        var page = FlightStepTests.FlightPage();
        page.Answer(ObeScripts.RoomCards, AllSoldOut);
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet(), CancellationToken.None);

        Assert.Equal("Every room at the resort SLU is sold out for these dates, so no room leads to the flights.", result.NotAvailable);
        Assert.Null(result.Options);
        Assert.Null(result.Error);
        Assert.Equal($"wait {ObeSelectors.RoomListReady}", page.Gestures[^1]);
    }



    [Theory]
    [InlineData(Cabin.Business, 2, "Only economy can be looked up yet: where the site's form chooses a cabin has not been captured (docs/API-NOTES.md, open point 4).")]
    [InlineData(Cabin.Economy, 3, "Only two adults can be looked up yet: how the site's form chooses guests has not been captured (docs/API-NOTES.md, open point 3).")]
    [InlineData(Cabin.Business, 3, "Only two adults can be looked up yet: how the site's form chooses guests has not been captured (docs/API-NOTES.md, open point 3).")]
    public async Task LookUpFlightsAsync_when_the_site_cannot_be_asked_yet_fails_without_touching_the_page(Cabin cabin, int adults, string error)
    {
        var page = FlightStepTests.FlightPage();
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet() with { Cabin = cabin, AdultCount = adults }, CancellationToken.None);

        Assert.Equal(error, result.Error);
        Assert.Null(result.Options);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_the_claim_does_not_check_out_fails_without_touching_the_page()
    {
        var page = FlightStepTests.FlightPage();
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet() with { DepartureAirportCode = "phl" }, CancellationToken.None);

        Assert.Equal("The departure airport code is not three capital letters.", result.Error);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_the_flights_step_does_not_read_fails_as_page_changed()
    {
        var page = FlightStepTests.FlightPage();
        await using var site = Site(page);

        var result = await site.LookUpFlightsAsync(FlightSet() with { GatewayAirportCode = "MBJ" }, CancellationToken.None);

        Assert.Equal
        (
            "BookingSiteException: The Flights step does not read. The Flights step is for PHL to UVF, not PHL to MBJ.",
            result.Error
        );
        Assert.Null(result.Options);
        Assert.Equal(AbortKind.SiteChanged, site.LastFailureKind);
        Assert.Equal(BookingSite.Retries + 1, page.Gestures.Count(gesture => gesture.StartsWith("go ", StringComparison.Ordinal)));
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_the_flight_set_is_null_throws()
    {
        await using var site = Site(FlightStepTests.FlightPage());

        await Assert.ThrowsAsync<ArgumentNullException>(() => site.LookUpFlightsAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task LookUpFlightsAsync_when_the_breaker_has_tripped_throws()
    {
        var page = FlightStepTests.FlightPage();
        page.GoToFailure = new InvalidOperationException("broken");
        await using var site = Site(page);

        for (var lookup = 0; lookup < BookingSite.FailuresToTrip; lookup++)
        {
            await site.LookUpFlightsAsync(FlightSet(), CancellationToken.None);
        }

        Assert.True(site.IsBreakerTripped);
        await Assert.ThrowsAsync<InvalidOperationException>(() => site.LookUpFlightsAsync(FlightSet(), CancellationToken.None));
    }



    private static BookingSite Site(ScriptedBookingPage page) =>
        new
        (
            _ => Task.FromResult<IBookingPage>(page),
            owned: null,
            Form,
            new LookupPacer(new WorkerSettings(0, 0), TestClock.Create())
        );



    private static ClaimedFlightSet FlightSet() =>
        new
        (
            Guid.NewGuid(),
            Attempt,
            TestClock.DefaultStart.AddMinutes(5),
            "SLU",
            "PHL",
            "UVF",
            new DateOnly(2026, 8, 9),
            new DateOnly(2026, 8, 14),
            Cabin.Economy,
            AdultCount: 2,
            ChildCount: 0,
            InfantCount: 0
        );
}
