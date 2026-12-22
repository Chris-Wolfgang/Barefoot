using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit;

/// <summary>
/// A room lookup end to end on a page with no browser behind it: every way one attempt can end.
/// The retries and the breaker are the run loop's (bf-scraper's RunWorker).
/// </summary>
public sealed class BookingSiteRoomTests
{
    private static readonly Uri Form = new("https://booking.example.com/room/");

    private static readonly Guid Attempt = Guid.NewGuid();



    [Fact]
    public async Task LookUpRoomsAsync_when_the_site_shows_rooms_returns_them()
    {
        var page = SitePage();
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);

        Assert.Equal(Attempt, result.Attempt);
        Assert.Equal(["RP", "CL"], result.Rooms!.Select(room => room.CategoryCode));
        Assert.Null(result.Error);
        Assert.Null(result.NotAvailable);
        Assert.Equal("go /room/", page.Gestures[0]);
        Assert.Equal($"select {ObeSelectors.ResortSelect}=SLU", page.Gestures[2]);
        Assert.Contains($"hover {ObeSelectors.CalendarCell(new DateOnly(2026, 8, 14))}", page.Gestures);
        Assert.Equal
        (
            [$"click {ObeSelectors.NoFlightsChoice}", $"click {ObeSelectors.ContinueButton}", $"wait {ObeSelectors.RoomListReady}"],
            page.Gestures.TakeLast(3)
        );
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_site_does_not_list_the_resort_returns_not_available()
    {
        var page = SitePage();
        page.Missing.Add(ObeSelectors.ResortOption("SLU"));
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);

        Assert.Equal("The booking site does not list the resort SLU.", result.NotAvailable);
        Assert.Null(result.Rooms);
        Assert.Null(result.Error);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_claim_does_not_check_out_fails_without_touching_the_page()
    {
        var page = SitePage();
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup() with { ResortCode = "slu" }, CancellationToken.None);

        Assert.Equal("The resort code is not capital letters and digits.", result.Error);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_party_is_not_two_adults_fails_without_touching_the_page()
    {
        var page = SitePage();
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup() with { ChildCount = 1 }, CancellationToken.None);

        Assert.Equal(SiteLimits.Guests(2, 1, 0), result.Error);
        Assert.Null(result.Rooms);
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_page_changed_throws_after_one_try()
    {
        var page = SitePage();
        page.Answer(ObeScripts.RoomCards, """{"cards":[],"unmatched":3}""");
        await using var site = Site(page);

        var failure = await Assert.ThrowsAsync<BookingSiteException>(() => site.LookUpRoomsAsync(Lookup(), CancellationToken.None));

        Assert.Equal("3 category codes on the Room step are not on a card of their own.", failure.Message);
        Assert.Equal(AbortKind.SiteChanged, FailureKinds.Of(failure));
        Assert.Equal(1, page.Gestures.Count(gesture => string.Equals(gesture, "go /room/", StringComparison.Ordinal)));
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_room_list_never_loads_throws_as_not_responding()
    {
        var page = SitePage();
        page.Missing.Add(ObeSelectors.RoomListReady);
        await using var site = Site(page);

        var failure = await Assert.ThrowsAsync<TimeoutException>(() => site.LookUpRoomsAsync(Lookup(), CancellationToken.None));

        Assert.Equal("Waited 45 s for the room list.", failure.Message);
        Assert.Equal(AbortKind.SiteNotResponding, FailureKinds.Of(failure));
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_operator_cancels_throws_and_counts_nothing()
    {
        var page = SitePage();
        await using var site = Site(page);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => site.LookUpRoomsAsync(Lookup(), new CancellationToken(canceled: true)));

        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_given_no_lookup_throws()
    {
        await using var site = Site(SitePage());

        await Assert.ThrowsAsync<ArgumentNullException>(() => site.LookUpRoomsAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task OpenAsync_when_chromium_starts_opens_a_site_that_closes_it()
    {
        var site = await BookingSite.OpenAsync(new BrowserOptions(Headless: true), CancellationToken.None);

        var refused = await site.LookUpRoomsAsync(Lookup() with { ResortCode = "slu" }, CancellationToken.None);
        await site.DisposeAsync();

        Assert.Equal("The resort code is not capital letters and digits.", refused.Error);
    }



    private static ScriptedBookingPage SitePage()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "shown");
        page.Answer(ObeScripts.RoomCards, RoomStepTests.TwoCards);

        return page;
    }



    private static BookingSite Site(ScriptedBookingPage page) =>
        new
        (
            _ => Task.FromResult<IBookingPage>(page),
            owned: null,
            Form
        );



    private static ClaimedLookup Lookup() =>
        new
        (
            Guid.NewGuid(),
            Attempt,
            TestClock.DefaultStart.AddMinutes(5),
            "SLU",
            new DateOnly(2026, 8, 9),
            new DateOnly(2026, 8, 14),
            AdultCount: 2,
            ChildCount: 0,
            InfantCount: 0
        );
}
