using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Rooms;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Selectors;

/// <summary>
/// The in-page scripts and the Vacation form selectors, run in a headless Chromium against
/// hand-made pages shaped as docs/API-NOTES.md describes the site (Barefoot#85). The owner's first
/// captured pages are meant to replace these (ADR 0017 §14).
/// </summary>
[Collection(ChromiumCollection.Name)]
public sealed class ObeScriptsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private const string RoomList =
        """
        <div class="cards">
          <div class="card"><h3>Grande Suite</h3><p><span>Category Level: Butler Level</span></p><p><span>Category Code: RP</span></p><p>Room All–Inclusive Price: $14,044</p><button>ROOM DETAILS</button></div>
          <div class="card"><h3>Club Room</h3><p><span>Category Level:</span></p><p>Club Level</p><p><span>Category Code: CL</span></p><p>4 ROOMS LEFT</p><p>$9,100</p></div>
          <div class="card"><h3>Luxury Room</h3><p>Category Level: Luxury Level</p><p>Category Code: LX</p><p>SOLD OUT for your dates</p></div>
        </div>
        """;

    private readonly LocalPages _pages;



    public ObeScriptsTests(LocalPages pages)
    {
        _pages = pages;
    }



    [Fact]
    public async Task RoomCards_when_run_on_a_room_list_hands_back_each_card_s_texts()
    {
        var page = await OpenAsync("/rooms/", RoomList);

        var read = PageJson.Read<RoomCardsRead>(await page.ReadAsync(ObeScripts.RoomCards, CancellationToken.None), "the room cards");

        Assert.Equal(0, read.Unmatched);
        Assert.Equal
        (
            [
                new RoomCardTexts("Grande Suite", "Butler Level", "RP", "Room All–Inclusive Price: $14,044", null),
                new RoomCardTexts("Club Room", "Club Level", "CL", "$9,100", "4 ROOMS LEFT"),
                new RoomCardTexts("Luxury Room", "Luxury Level", "LX", null, "SOLD OUT for your dates"),
            ],
            read.Cards
        );
    }



    [Fact]
    public async Task RoomCards_when_codes_share_one_container_counts_them_unmatched()
    {
        var page = await OpenAsync
        (
            "/shared/",
            "<div><p>Category Level: Butler Level</p><p>Category Code: RP</p><p>Category Code: CL</p><p>$1</p></div><div><p>Category Code: LX</p></div>"
        );

        var read = PageJson.Read<RoomCardsRead>(await page.ReadAsync(ObeScripts.RoomCards, CancellationToken.None), "the room cards");

        Assert.Empty(read.Cards);
        Assert.Equal(3, read.Unmatched);
    }



    [Theory]
    [InlineData("<form id=\"datesForm\"><button>Check-In Date</button><button>Check-Out Date</button></form>", "empty")]
    [InlineData("<form id=\"datesForm\"><button>Aug 9, 2026</button><button>Aug 14, 2026</button></form>", "shown")]
    [InlineData("<form id=\"datesForm\" style=\"display:none\"><button>Check-Out Date</button></form><form id=\"datesForm\"><button>Aug 14, 2026</button></form>", "shown")]
    [InlineData("<p>no form</p>", "missing")]
    public async Task CheckOutState_when_run_reads_the_visible_dates_form(string html, string state)
    {
        var page = await OpenAsync($"/dates-{state}-{html.Length}/", html);

        Assert.Equal(state, await page.ReadAsync(ObeScripts.CheckOutState, CancellationToken.None));
    }



    [Fact]
    public async Task ResortListReady_when_the_list_has_options_turns_true()
    {
        var page = await OpenAsync("/resorts/", "<select name=\"rstCode\"><option value=\"\">Choose</option><option value=\"SLU\">One</option></select>");

        await page.WaitForScriptAsync("the resort list", ObeScripts.ResortListReady, Limit, CancellationToken.None);

        Assert.Equal(1, await page.CountAsync(ObeSelectors.ResortOption("SLU"), CancellationToken.None));
        Assert.Equal(0, await page.CountAsync(ObeSelectors.ResortOption("SLX"), CancellationToken.None));
    }



    [Fact]
    public async Task ResortListReady_when_the_list_is_empty_stays_false()
    {
        var page = await OpenAsync("/no-resorts/", "<select name=\"rstCode\"><option value=\"\">Choose</option></select>");

        await Assert.ThrowsAsync<TimeoutException>
        (
            () => page.WaitForScriptAsync("the resort list", ObeScripts.ResortListReady, TimeSpan.FromMilliseconds(300), CancellationToken.None)
        );
    }



    [Fact]
    public async Task VacationFormSelectors_when_used_on_the_form_find_each_control()
    {
        var page = await OpenAsync
        (
            "/form/",
            """
            <button onclick="window.seen = (window.seen || '') + 'in '">Check-In Date</button>
            <label><input type="radio" name="flightsForm.airIncluded" onclick="window.seen += 'none '">No, thank you</label>
            <button onclick="window.seen += 'go'">CONTINUE</button>
            <div role="button" data-testid="calendar-cell-ui" data-date="2026-08-09">9</div>
            <div role="button" data-testid="calendar-cell-ui" data-date="2026-08-14" style="display:none">14</div>
            <p>Category Code: RP</p>
            """
        );

        Assert.True(await page.ClickAsync(ObeSelectors.CheckInField, force: false, CancellationToken.None));
        Assert.True(await page.ClickAsync(ObeSelectors.NoFlightsChoice, force: false, CancellationToken.None));
        Assert.True(await page.ClickAsync(ObeSelectors.ContinueButton, force: false, CancellationToken.None));
        await page.WaitForSelectorAsync("the room list", ObeSelectors.RoomListReady, Limit, CancellationToken.None);

        Assert.Equal("in none go", await page.ReadAsync("() => window.seen", CancellationToken.None));
        Assert.Equal(1, await page.CountAsync(ObeSelectors.VisibleCalendarCell(new DateOnly(2026, 8, 9)), CancellationToken.None));
        Assert.Equal(0, await page.CountAsync(ObeSelectors.VisibleCalendarCell(new DateOnly(2026, 8, 14)), CancellationToken.None));
    }



    private async Task<IBookingPage> OpenAsync(string path, string html)
    {
        _pages.Serve(path, $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"></head><body>{html}</body></html>");
        var page = await _pages.Browser.PageAsync(CancellationToken.None);
        await page.GoToAsync(LocalPages.At(path), Limit, CancellationToken.None);

        return page;
    }
}
