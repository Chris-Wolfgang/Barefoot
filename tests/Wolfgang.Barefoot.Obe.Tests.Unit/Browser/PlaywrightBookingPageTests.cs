using Wolfgang.Barefoot.Obe.Browser;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

/// <summary>
/// Every gesture and read of the Playwright page, in a headless Chromium against pages served by
/// <see cref="LocalPages"/>. Each test opens its own path, so the tests share one browser.
/// </summary>
[Collection(ChromiumCollection.Name)]
public sealed class PlaywrightBookingPageTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);

    /// <summary>A hidden copy first and a visible copy second, as the site renders its controls.</summary>
    private const string TwoCopies =
        """
        <div style="display:none"><button class="go" onclick="window.seen = 'hidden'">Go</button></div>
        <div><button class="go" onclick="window.seen = 'visible'">Go</button></div>
        """;

    /// <summary>A button that moves all the time, so it is never still enough for an ordinary click.</summary>
    private const string Wiggling =
        """
        <style>@keyframes wiggle { from { transform: translateX(0); } to { transform: translateX(3px); } }</style>
        <button id="moving" style="width:120px;height:40px;animation:wiggle 50ms infinite alternate" onclick="window.seen = 'clicked'">Move</button>
        """;

    private readonly LocalPages _pages;



    public PlaywrightBookingPageTests(LocalPages pages)
    {
        _pages = pages;
    }



    [Fact]
    public async Task GoToAsync_when_the_page_is_served_returns_200()
    {
        var page = await OpenAsync("/served/", "<p>here</p>");

        Assert.Equal(200, await page.GoToAsync(LocalPages.At("/served/"), Long, CancellationToken.None));
    }



    [Fact]
    public async Task GoToAsync_when_the_page_is_not_served_returns_404()
    {
        var page = await _pages.Browser.PageAsync(CancellationToken.None);

        Assert.Equal(404, await page.GoToAsync(LocalPages.At("/nowhere/"), Long, CancellationToken.None));
    }



    [Fact]
    public async Task GoToAsync_when_given_no_address_throws()
    {
        var page = await _pages.Browser.PageAsync(CancellationToken.None);

        await Assert.ThrowsAsync<ArgumentNullException>(() => page.GoToAsync(null!, Long, CancellationToken.None));
    }



    [Fact]
    public async Task WaitForSelectorAsync_when_the_element_shows_late_completes()
    {
        var page = await OpenAsync
        (
            "/late/",
            "<script>setTimeout(() => document.body.insertAdjacentHTML('beforeend', '<p id=\"late\">late</p>'), 100);</script>"
        );

        await page.WaitForSelectorAsync("the late text", "#late", Long, CancellationToken.None);

        Assert.Equal("1", await page.ReadAsync("() => String(document.querySelectorAll('#late').length)", CancellationToken.None));
    }



    [Fact]
    public async Task WaitForSelectorAsync_when_only_a_hidden_copy_exists_throws_a_timeout_naming_what()
    {
        var page = await OpenAsync("/hidden/", "<p id=\"gone\" style=\"display:none\">gone</p>");

        var thrown = await Assert.ThrowsAsync<TimeoutException>
        (
            () => page.WaitForSelectorAsync("the room list", "#gone", Short, CancellationToken.None)
        );

        Assert.Equal("Waited 0.3 s for the room list.", thrown.Message);
    }



    [Fact]
    public async Task WaitForScriptAsync_when_the_script_turns_true_completes()
    {
        var page = await OpenAsync("/script/", "<script>setTimeout(() => { window.ready = true; }, 100);</script>");

        await page.WaitForScriptAsync("readiness", "() => window.ready === true", Long, CancellationToken.None);

        Assert.Equal("true", await page.ReadAsync("() => String(window.ready)", CancellationToken.None));
    }



    [Fact]
    public async Task WaitForScriptAsync_when_the_script_stays_false_throws_a_timeout_naming_what()
    {
        var page = await OpenAsync("/never/", "<p>never</p>");

        var thrown = await Assert.ThrowsAsync<TimeoutException>
        (
            () => page.WaitForScriptAsync("the resort list", "() => false", Short, CancellationToken.None)
        );

        Assert.Equal("Waited 0.3 s for the resort list.", thrown.Message);
    }



    [Fact]
    public async Task WaitForAddressAsync_when_a_link_is_followed_completes()
    {
        _pages.Serve("/details/", "<p>details</p>");
        var page = await OpenAsync("/link/", "<a id=\"go\" href=\"/details/\">Details</a>");

        Assert.True(await page.ClickAsync("#go", force: false, CancellationToken.None));
        await page.WaitForAddressAsync("the details", "**/details/**", Long, CancellationToken.None);

        Assert.Equal("/details/", await page.ReadAsync("() => location.pathname", CancellationToken.None));
    }



    [Fact]
    public async Task WaitForAddressAsync_when_the_address_does_not_change_throws_a_timeout()
    {
        var page = await OpenAsync("/stay/", "<p>stay</p>");

        await Assert.ThrowsAsync<TimeoutException>
        (
            () => page.WaitForAddressAsync("the flights", "**/itineraries/**", Short, CancellationToken.None)
        );
    }



    [Fact]
    public async Task CountAsync_when_one_copy_is_hidden_counts_both()
    {
        var page = await OpenAsync("/count/", TwoCopies);

        Assert.Equal(2, await page.CountAsync("button.go", CancellationToken.None));
    }



    [Fact]
    public async Task CountAsync_when_the_operator_has_cancelled_throws()
    {
        var page = await OpenAsync("/cancel/", TwoCopies);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => page.CountAsync("button.go", new CancellationToken(canceled: true)));
    }



    [Fact]
    public async Task SelectOptionAsync_when_the_list_is_hidden_chooses_the_value()
    {
        var page = await OpenAsync
        (
            "/select/",
            "<select name=\"pick\" style=\"display:none\"><option value=\"\">Choose</option><option value=\"AB1\">One</option></select>"
        );

        await page.SelectOptionAsync("select[name='pick']", "AB1", CancellationToken.None);

        Assert.Equal("AB1", await page.ReadAsync("() => document.querySelector(\"select[name='pick']\").value", CancellationToken.None));
    }



    [Fact]
    public async Task ClickAsync_when_a_hidden_copy_comes_first_clicks_the_visible_one()
    {
        var page = await OpenAsync("/click/", TwoCopies);

        Assert.True(await page.ClickAsync("button.go", force: true, CancellationToken.None));

        Assert.Equal("visible", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task ClickAsync_when_no_copy_is_visible_clicks_nothing_and_returns_false()
    {
        var page = await OpenAsync("/noclick/", "<button class=\"go\" style=\"display:none\" onclick=\"window.seen = 'hidden'\">Go</button>");

        Assert.False(await page.ClickAsync("button.go", force: false, CancellationToken.None));

        Assert.Null(await page.ReadAsync("() => window.seen ?? null", CancellationToken.None));
    }



    [Fact]
    public async Task HoverAsync_when_the_element_is_visible_moves_the_mouse_over_it()
    {
        var page = await OpenAsync("/hover/", "<div id=\"cell\" style=\"width:50px;height:50px\" onmouseover=\"window.seen = 'over'\">cell</div>");

        Assert.True(await page.HoverAsync("#cell", CancellationToken.None));

        Assert.Equal("over", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task HoverAsync_when_nothing_matches_returns_false()
    {
        var page = await OpenAsync("/nohover/", "<p>none</p>");

        Assert.False(await page.HoverAsync("#cell", CancellationToken.None));
    }



    [Fact]
    public async Task TypeAsync_when_the_field_is_visible_types_the_text_into_it()
    {
        var page = await OpenAsync("/type/", "<input name=\"city\">");

        Assert.True(await page.TypeAsync("input[name='city']", "PHL", CancellationToken.None));

        Assert.Equal("PHL", await page.ReadAsync("() => document.querySelector(\"input[name='city']\").value", CancellationToken.None));
    }



    [Fact]
    public async Task TypeAsync_when_no_field_matches_returns_false()
    {
        var page = await OpenAsync("/notype/", "<p>none</p>");

        Assert.False(await page.TypeAsync("input[name='city']", "PHL", CancellationToken.None));
    }



    [Fact]
    public async Task PressAsync_when_a_field_has_the_focus_presses_the_key_in_it()
    {
        var page = await OpenAsync("/press/", "<input id=\"field\" autofocus onkeydown=\"window.seen = event.key\">");

        Assert.True(await page.ClickAsync("#field", force: false, CancellationToken.None));
        await page.PressAsync("Enter", CancellationToken.None);

        Assert.Equal("Enter", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task ClickAtAsync_when_given_a_point_clicks_there()
    {
        var page = await OpenAsync("/point/", "<script>document.addEventListener('click', e => { window.seen = e.clientX + ',' + e.clientY; });</script>");

        await page.ClickAtAsync(40, 30, CancellationToken.None);

        Assert.Equal("40,30", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task ReadAsync_when_run_reads_the_window_size()
    {
        var page = await OpenAsync("/size/", "<p>size</p>");

        Assert.Equal
        (
            $"{BookingBrowser.WindowWidth}x{BookingBrowser.WindowHeight}",
            await page.ReadAsync("() => window.innerWidth + 'x' + window.innerHeight", CancellationToken.None)
        );
    }



    [Fact]
    public async Task PauseAsync_when_the_operator_has_cancelled_throws()
    {
        var page = await _pages.Browser.PageAsync(CancellationToken.None);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => page.PauseAsync(Long, new CancellationToken(canceled: true)));
    }



    [Fact]
    public async Task PauseAsync_when_the_time_passes_completes()
    {
        var page = await _pages.Browser.PageAsync(CancellationToken.None);

        await page.PauseAsync(TimeSpan.FromMilliseconds(1), CancellationToken.None);

        Assert.NotNull(page);
    }



    [Fact]
    public async Task GoToAsync_when_the_page_answers_too_late_throws_a_timeout_naming_the_page()
    {
        _pages.ServeSlowly("/slow/", "<p>slow</p>");
        var page = await _pages.Browser.PageAsync(CancellationToken.None);

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => page.GoToAsync(LocalPages.At("/slow/"), Short, CancellationToken.None));

        Assert.Equal("Waited 0.3 s for the page /slow/.", thrown.Message);
    }



    [Fact]
    public async Task ClickAsync_when_forced_clicks_a_control_that_never_stands_still()
    {
        var page = await OpenAsync("/wiggle/", Wiggling);

        Assert.True(await page.ClickAsync("#moving", force: true, CancellationToken.None));

        Assert.Equal("clicked", await page.ReadAsync("() => window.seen", CancellationToken.None));
    }



    [Fact]
    public async Task ClickAsync_when_not_forced_on_a_control_that_never_stands_still_throws_a_timeout()
    {
        var page = WithShortGestures(await OpenAsync("/wiggle-wait/", Wiggling));

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => page.ClickAsync("#moving", force: false, CancellationToken.None));

        Assert.Equal("Waited 0.3 s for #moving.", thrown.Message);
    }



    [Fact]
    public async Task ReadAsync_when_the_script_never_answers_throws_a_timeout()
    {
        var page = WithShortGestures(await OpenAsync("/silent/", "<p>silent</p>"));

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => page.ReadAsync("() => new Promise(() => {})", CancellationToken.None));

        Assert.Equal("Waited 0.3 s for a script.", thrown.Message);
    }



    [Fact]
    public async Task PressAsync_when_the_operator_has_cancelled_presses_nothing()
    {
        var page = await OpenAsync("/nopress/", "<input id=\"field\" onkeydown=\"window.seen = event.key\">");
        Assert.True(await page.ClickAsync("#field", force: false, CancellationToken.None));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => page.PressAsync("Enter", new CancellationToken(canceled: true)));

        Assert.Null(await page.ReadAsync("() => window.seen ?? null", CancellationToken.None));
    }



    /// <summary>
    /// The same page with a short limit on each gesture, for a test of a gesture that cannot finish:
    /// the shared browser's limit is long, so that a busy machine does not fail the other tests.
    /// </summary>
    private static PlaywrightBookingPage WithShortGestures(IBookingPage page) =>
        new(((PlaywrightBookingPage)page).Page, Short);



    private async Task<IBookingPage> OpenAsync(string path, string html)
    {
        _pages.Serve(path, html);
        var page = await _pages.Browser.PageAsync(CancellationToken.None);
        await page.GoToAsync(LocalPages.At(path), Long, CancellationToken.None);

        return page;
    }
}
