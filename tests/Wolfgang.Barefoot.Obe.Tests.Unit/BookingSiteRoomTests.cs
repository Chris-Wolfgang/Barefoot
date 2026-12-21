using System.Runtime.CompilerServices;
using Microsoft.Playwright;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Pacing;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit;

/// <summary>
/// A room lookup end to end on a page with no browser behind it: every way it can end, and the
/// retries and breaker it runs under.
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
        Assert.Null(site.LastFailureKind);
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
    public async Task LookUpRoomsAsync_when_the_page_changed_fails_loudly_after_every_retry()
    {
        var page = SitePage();
        page.Answer(ObeScripts.RoomCards, """{"cards":[],"unmatched":3}""");
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);

        Assert.Equal("BookingSiteException: 3 category codes on the Room step are not on a card of their own.", result.Error);
        Assert.Null(result.Rooms);
        Assert.Equal(BookingSite.Retries + 1, page.Gestures.Count(gesture => string.Equals(gesture, "go /room/", StringComparison.Ordinal)));
        Assert.Equal(AbortKind.SiteChanged, site.LastFailureKind);
        Assert.False(site.IsBreakerTripped);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_room_list_never_loads_fails_as_not_responding()
    {
        var page = SitePage();
        page.Missing.Add(ObeSelectors.RoomListReady);
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);

        Assert.Equal("TimeoutException: Waited 45 s for the room list.", result.Error);
        Assert.Equal(AbortKind.SiteNotResponding, site.LastFailureKind);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_a_retry_succeeds_returns_the_rooms()
    {
        var page = SitePage();
        page.GoToFailure = new PlaywrightException("net::ERR_CONNECTION_RESET");
        var tries = new StrongBox<int>(0);
        page.AfterGesture = (current, gesture) =>
        {
            if (string.Equals(gesture, "go /room/", StringComparison.Ordinal) && ++tries.Value == 2)
            {
                current.GoToFailure = null;
            }
        };
        await using var site = Site(page);

        var result = await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);

        Assert.NotNull(result.Rooms);
        Assert.Equal(2, tries.Value);
        Assert.Null(site.LastFailureKind);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_enough_lookups_fail_in_a_row_trips_and_refuses_the_next()
    {
        var page = SitePage();
        page.GoToFailure = new InvalidOperationException("broken");
        await using var site = Site(page);

        for (var lookup = 0; lookup < BookingSite.FailuresToTrip; lookup++)
        {
            Assert.Equal("InvalidOperationException: broken", (await site.LookUpRoomsAsync(Lookup(), CancellationToken.None)).Error);
        }

        Assert.True(site.IsBreakerTripped);
        Assert.Null(site.LastFailureKind);
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => site.LookUpRoomsAsync(Lookup(), CancellationToken.None));
        Assert.Equal("The breaker has tripped: the run must stop and wait for a resume.", refused.Message);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_a_lookup_succeeds_between_failures_starts_the_count_again()
    {
        var page = SitePage();
        await using var site = Site(page);

        await FailAsync(site, page, BookingSite.FailuresToTrip - 1);
        page.GoToFailure = null;
        await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);
        await FailAsync(site, page, BookingSite.FailuresToTrip - 1);

        Assert.False(site.IsBreakerTripped);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_the_operator_cancels_throws_and_counts_nothing()
    {
        var page = SitePage();
        await using var site = Site(page);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => site.LookUpRoomsAsync(Lookup(), new CancellationToken(canceled: true)));

        Assert.Empty(page.Gestures);
        Assert.Null(site.LastFailureKind);
    }



    [Fact]
    public async Task LookUpRoomsAsync_when_given_no_lookup_throws()
    {
        await using var site = Site(SitePage());

        await Assert.ThrowsAsync<ArgumentNullException>(() => site.LookUpRoomsAsync(null!, CancellationToken.None));
    }



    [Fact]
    public void KindOf_when_given_each_failure_names_its_kind()
    {
        Assert.Equal(AbortKind.SiteBlocked, BookingSite.KindOf(new BookingSiteException(AbortKind.SiteBlocked, "refused")));
        Assert.Equal(AbortKind.SiteNotResponding, BookingSite.KindOf(new TimeoutException()));
        Assert.Equal(AbortKind.SiteNotResponding, BookingSite.KindOf(new PlaywrightException("closed")));
        Assert.Null(BookingSite.KindOf(new InvalidOperationException()));
    }



    [Fact]
    public async Task OpenAsync_when_the_settings_are_negative_throws_before_starting_a_browser()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>
        (
            () => BookingSite.OpenAsync(new BrowserOptions(Headless: true), new WorkerSettings(-1, 0), TestClock.Create(), CancellationToken.None)
        );
    }



    [Fact]
    public async Task OpenAsync_when_chromium_starts_opens_a_site_that_closes_it()
    {
        var site = await BookingSite.OpenAsync(new BrowserOptions(Headless: true), new WorkerSettings(0, 0), TestClock.Create(), CancellationToken.None);

        Assert.False(site.IsBreakerTripped);

        await site.DisposeAsync();
    }



    private static async Task FailAsync(BookingSite site, ScriptedBookingPage page, int times)
    {
        page.GoToFailure = new InvalidOperationException("broken");

        for (var lookup = 0; lookup < times; lookup++)
        {
            await site.LookUpRoomsAsync(Lookup(), CancellationToken.None);
        }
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
            Form,
            new LookupPacer(new WorkerSettings(0, 0), TestClock.Create())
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
