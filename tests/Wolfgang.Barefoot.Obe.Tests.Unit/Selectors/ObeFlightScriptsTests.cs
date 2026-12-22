using System.Globalization;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Flights;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Selectors;

/// <summary>
/// The in-page scripts and selectors of the way to the Flights step, run in a headless Chromium
/// against hand-made pages shaped as docs/API-NOTES.md describes the site (Barefoot#85).
/// </summary>
[Collection(ChromiumCollection.Name)]
public sealed class ObeFlightScriptsTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private const string RoomList =
        """
        <div class="cards">
        <div class="card"><h3>Grande Suite</h3><p>Category Level: Butler Level</p><p>Category Code: RP</p><p>$14,044</p><button onclick="window.seen = 'RP'">ROOM DETAILS</button></div>
        <div class="card"><h3>Club Room</h3><p>Category Level: Club Level</p><p>Category Code: CL</p><p>$9,100</p><button onclick="window.seen = 'CL'">ROOM DETAILS</button></div>
        <div class="card"><h3>Luxury Room</h3><p>Category Level: Luxury Level</p><p>Category Code: LX</p><p>SOLD OUT</p></div>
        </div>
        """;

    private const string Leg =
        """
        <div data-testid="detail-card-ui">
          <div data-testid="flight-number-ui">American Airlines Flight # {0}<br>{1}<br>Standard Economy (Q)</div>
          <div data-testid="departing-ui">Departing:<br>{2}</div>
          <div data-testid="arriving-ui">Arriving:<br>{3}</div>
        </div>
        """;

    private readonly LocalPages _pages;



    public ObeFlightScriptsTests(LocalPages pages)
    {
        _pages = pages;
    }



    [Fact]
    public async Task MarkRoomDetails_when_the_room_has_a_button_marks_that_room_s_button_only()
    {
        var page = await OpenAsync("/rooms-mark/", RoomList);

        Assert.Equal(ObeScripts.Marked, await page.ReadAsync(ObeScripts.MarkRoomDetails("CL"), CancellationToken.None));
        Assert.Equal(1, await page.CountAsync(ObeSelectors.MarkedRoomDetails, CancellationToken.None));
        Assert.True(await page.ClickAsync(ObeSelectors.MarkedRoomDetails, force: false, CancellationToken.None));
        Assert.Equal("CL", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Theory]
    [InlineData("LX", "no-button")]
    [InlineData("C", "no-card")]
    [InlineData("XY", "no-card")]
    public async Task MarkRoomDetails_when_the_room_has_no_button_says_why_and_marks_nothing(string code, string answer)
    {
        var page = await OpenAsync("/rooms-none/", RoomList);

        Assert.Equal(answer, await page.ReadAsync(ObeScripts.MarkRoomDetails(code), CancellationToken.None));
        Assert.Equal(0, await page.CountAsync(ObeSelectors.MarkedRoomDetails, CancellationToken.None));
    }



    [Theory]
    [InlineData("rp")]
    [InlineData("R P")]
    [InlineData("RP')")]
    public void MarkRoomDetails_when_the_code_is_not_a_category_code_throws(string code)
    {
        var thrown = Assert.Throws<ArgumentException>(() => ObeScripts.MarkRoomDetails(code));

        Assert.Equal("categoryCode", thrown.ParamName);
        Assert.StartsWith("A category code is capital letters and digits.", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task TextOfVisible_when_one_copy_is_hidden_reads_the_visible_one()
    {
        var page = await OpenAsync
        (
            "/suggest/",
            """
            <div role="option" data-key="PHL" style="display:none">HIDDEN (PHL)</div>
            <div role="option" data-key="PHL">  PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)  </div>
            """
        );

        Assert.Equal
        (
            "PHILADELPHIA, PENNSYLVANIA(PA), USA (PHL)",
            await page.ReadAsync(ObeScripts.TextOfVisible(ObeSelectors.AirportOption("PHL")), CancellationToken.None)
        );
        Assert.Null(await page.ReadAsync(ObeScripts.TextOfVisible(ObeSelectors.AirportOption("EWR")), CancellationToken.None));
    }



    [Fact]
    public async Task FlightSelectors_when_used_on_the_form_and_the_details_find_each_control()
    {
        var page = await OpenAsync
        (
            "/flight-form/",
            """
            <label><input type="radio" name="flightsForm.airIncluded" onclick="window.seen = 'yes '">Yes, please</label>
            <button onclick="window.seen += 'select'">SELECT ROOM &amp; CONTINUE</button>
            """
        );

        Assert.True(await page.ClickAsync(ObeSelectors.YesFlightsChoice, force: false, CancellationToken.None));
        Assert.True(await page.ClickAsync(ObeSelectors.SelectRoomAndContinue, force: true, CancellationToken.None));
        Assert.Equal("yes select", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task Itineraries_when_run_on_the_flights_step_reads_through_the_list_reader()
    {
        var page = await OpenAsync("/itineraries-read/", FlightsStep(2));

        Assert.Equal("2", await page.ReadAsync(ObeScripts.OpenItineraries, CancellationToken.None));
        await page.WaitForSelectorAsync("the legs", ObeSelectors.Leg, Limit, CancellationToken.None);
        var texts = PageJson.Read<ItineraryListTexts>(await page.ReadAsync(ObeScripts.Itineraries, CancellationToken.None), "the round trips");

        Assert.True(ItineraryListReader.TryRead(texts, "PHL", "UVF", "RP", out var itineraries, out var error), error);
        Assert.Equal([15750.66m, 16001.10m], itineraries.Select(itinerary => itinerary.TotalAmount));
        Assert.False(itineraries[0].Outbound.IsOvernight);
        Assert.True(itineraries[0].Return.IsOvernight);
        Assert.Equal(2, itineraries[1].Outbound.Legs.Count);
    }



    [Fact]
    public async Task OpenItineraries_when_a_summary_is_already_open_leaves_it_open()
    {
        var page = await OpenAsync("/itineraries-open/", FlightsStep(2).Replace("aria-expanded=\"false\" data-first", "aria-expanded=\"true\" data-first", StringComparison.Ordinal));

        Assert.Equal("2", await page.ReadAsync(ObeScripts.OpenItineraries, CancellationToken.None));
        Assert.Equal("1", await page.ReadAsync("() => String(window.opened || 0)", CancellationToken.None));
    }



    [Fact]
    public async Task Itineraries_when_the_heading_shows_twice_hands_back_both_so_the_reader_refuses()
    {
        var page = await OpenAsync("/itineraries-twice/", "<h2>EWR (EWR) - ST LUCIA HEWANORRA (UVF)</h2>" + FlightsStep(2));

        var texts = PageJson.Read<ItineraryListTexts>(await page.ReadAsync(ObeScripts.Itineraries, CancellationToken.None), "the round trips");

        Assert.Equal("EWR (EWR) - ST LUCIA HEWANORRA (UVF) | PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)", texts.HeadingText);
        Assert.False(ItineraryListReader.TryRead(texts, "PHL", "UVF", "RP", out _, out _));
    }



    [Theory]
    [InlineData("<p>loading</p>", false)]
    [InlineData("<p>0 ROUNDTRIPS MATCHING YOUR PREFERENCES</p>", true)]
    [InlineData("<div data-testid=\"card-itinerary-0\"></div>", true)]
    public async Task ItinerariesLoaded_when_run_tells_whether_the_step_has_loaded(string html, bool loaded)
    {
        var page = await OpenAsync($"/loaded-{loaded}-{html.Length}/", html);

        Assert.Equal(loaded ? "true" : "false", await page.ReadAsync($"() => String(({ObeScripts.ItinerariesLoaded})())", CancellationToken.None));
    }



    private static string FlightsStep(int cards)
    {
        var nonstopOut = string.Format(CultureInfo.InvariantCulture, Leg, "1252", "Sunday, Aug 09, 2026", "06:00 AM Philadelphia Intl Arpt (PHL)", "01:49 PM Hewanorra Intl (UVF)");
        var nonstopBack = string.Format(CultureInfo.InvariantCulture, Leg, "823", "Friday, Aug 14, 2026", "09:29 PM Hewanorra Intl (UVF)", "05:30 AM Philadelphia Intl Arpt (PHL)");
        var firstHop = string.Format(CultureInfo.InvariantCulture, Leg, "100", "Sunday, Aug 09, 2026", "06:00 AM Philadelphia Intl Arpt (PHL)", "09:00 AM Miami Intl (MIA)");
        var secondHop = string.Format(CultureInfo.InvariantCulture, Leg, "200", "Sunday, Aug 09, 2026", "11:00 AM Miami Intl (MIA)", "03:00 PM Hewanorra Intl (UVF)");

        var first =
            $"""
            <div data-testid="card-itinerary-0">
              <div data-testid="card-itinerary-summary-ui" aria-expanded="false" data-first onclick="window.opened = (window.opened || 0) + 1; this.setAttribute('aria-expanded', 'true'); this.parentElement.querySelectorAll('.legs').forEach(l => l.style.display = 'block')">
                <span>Leaving</span><span data-testid="itinerary-stops">0 Stops</span>
                <span>Returning</span><span data-testid="itinerary-overnight">- Overnight</span><span data-testid="itinerary-stops">0 Stops</span>
                <span data-testid="room-flight-price">$15,750.66</span>
              </div>
              <div class="legs" style="display:none" data-testid="departing-details-ui">{nonstopOut}</div>
              <div class="legs" style="display:none" data-testid="returning-details-ui">{nonstopBack}</div>
            </div>
            """;
        var second =
            $"""
            <div data-testid="card-itinerary-1">
              <div data-testid="card-itinerary-summary-ui" aria-expanded="false" onclick="window.opened = (window.opened || 0) + 1; this.setAttribute('aria-expanded', 'true'); this.parentElement.querySelectorAll('.legs').forEach(l => l.style.display = 'block')">
                <span>Leaving</span><span data-testid="itinerary-stops">1 Stop</span>
                <span>Returning</span><span data-testid="itinerary-stops">0 Stops</span>
                <span data-testid="room-flight-price">$16,001.10</span>
              </div>
              <div class="legs" style="display:none" data-testid="departing-details-ui">{firstHop}{secondHop}</div>
              <div class="legs" style="display:none" data-testid="returning-details-ui">{string.Format(CultureInfo.InvariantCulture, Leg, "824", "Friday, Aug 14, 2026", "03:29 PM Hewanorra Intl (UVF)", "08:30 PM Philadelphia Intl Arpt (PHL)")}</div>
            </div>
            """;

        return $"<h2>PHILADELPHIA (PHL) - ST LUCIA HEWANORRA (UVF)</h2><p>{cards} ROUNDTRIPS MATCHING YOUR PREFERENCES</p>{first}{second}";
    }



    private async Task<IBookingPage> OpenAsync(string path, string html)
    {
        _pages.Serve(path, $"<!DOCTYPE html><html><head><meta charset=\"utf-8\"></head><body>{html}</body></html>");
        var page = await _pages.Browser.PageAsync(CancellationToken.None);
        await page.GoToAsync(LocalPages.At(path), Limit, CancellationToken.None);

        return page;
    }
}
