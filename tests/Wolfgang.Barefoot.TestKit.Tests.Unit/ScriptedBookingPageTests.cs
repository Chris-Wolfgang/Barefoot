namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class ScriptedBookingPageTests
{
    private static readonly Uri Address = new("https://booking.example.com/room/");

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(3);

    private static readonly CancellationToken Cancelled = new(canceled: true);



    [Fact]
    public async Task GoToAsync_when_nothing_is_set_records_the_path_and_answers_200()
    {
        var page = new ScriptedBookingPage();

        Assert.Equal(200, await page.GoToAsync(Address, Limit, CancellationToken.None));
        Assert.Equal(["go /room/"], page.Gestures);
    }



    [Fact]
    public async Task GoToAsync_when_a_status_is_set_answers_it()
    {
        var page = new ScriptedBookingPage { Status = null };

        Assert.Null(await page.GoToAsync(Address, Limit, CancellationToken.None));
    }



    [Fact]
    public async Task GoToAsync_when_a_failure_is_set_throws_it()
    {
        var failure = new HttpRequestException("down");
        var page = new ScriptedBookingPage { GoToFailure = failure };

        Assert.Same(failure, await Assert.ThrowsAsync<HttpRequestException>(() => page.GoToAsync(Address, Limit, CancellationToken.None)));
    }



    [Fact]
    public async Task GoToAsync_when_given_no_address_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => new ScriptedBookingPage().GoToAsync(null!, Limit, CancellationToken.None));
    }



    [Fact]
    public async Task GoToAsync_when_cancelled_throws_and_records_nothing()
    {
        var page = new ScriptedBookingPage();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => page.GoToAsync(Address, Limit, Cancelled));
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task WaitForSelectorAsync_when_the_element_is_there_records_the_wait()
    {
        var page = new ScriptedBookingPage();

        await page.WaitForSelectorAsync("the list", "#list", Limit, CancellationToken.None);

        Assert.Equal(["wait #list"], page.Gestures);
    }



    [Fact]
    public async Task WaitForSelectorAsync_when_the_element_is_missing_throws_a_timeout_naming_what()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add("#list");

        var thrown = await Assert.ThrowsAsync<TimeoutException>(() => page.WaitForSelectorAsync("the list", "#list", Limit, CancellationToken.None));

        Assert.Equal("Waited 3 s for the list.", thrown.Message);
    }



    [Fact]
    public async Task WaitForScriptAsync_when_the_script_is_missing_throws_a_timeout()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add("() => ready");

        await Assert.ThrowsAsync<TimeoutException>(() => page.WaitForScriptAsync("readiness", "() => ready", Limit, CancellationToken.None));
        Assert.Equal(["wait-script readiness"], page.Gestures);
    }



    [Fact]
    public async Task WaitForAddressAsync_when_the_pattern_is_there_records_the_wait()
    {
        var page = new ScriptedBookingPage();

        await page.WaitForAddressAsync("the details", "**/details/**", Limit, CancellationToken.None);

        Assert.Equal(["wait-address **/details/**"], page.Gestures);
    }



    [Fact]
    public async Task CountAsync_when_missing_or_not_counts_0_or_1()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add("#gone");

        Assert.Equal(0, await page.CountAsync("#gone", CancellationToken.None));
        Assert.Equal(1, await page.CountAsync("#here", CancellationToken.None));
    }



    [Fact]
    public async Task CountAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ScriptedBookingPage().CountAsync("#here", Cancelled));
    }



    [Fact]
    public async Task SelectOptionAsync_when_the_list_is_there_records_the_value()
    {
        var page = new ScriptedBookingPage();

        await page.SelectOptionAsync("#list", "AB1", CancellationToken.None);

        Assert.Equal(["select #list=AB1"], page.Gestures);
    }



    [Fact]
    public async Task SelectOptionAsync_when_the_list_is_missing_throws_a_timeout()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add("#list");

        await Assert.ThrowsAsync<TimeoutException>(() => page.SelectOptionAsync("#list", "AB1", CancellationToken.None));
    }



    [Fact]
    public async Task ClickAsync_when_forced_or_not_records_which()
    {
        var page = new ScriptedBookingPage();

        Assert.True(await page.ClickAsync("#a", force: false, CancellationToken.None));
        Assert.True(await page.ClickAsync("#a", force: true, CancellationToken.None));

        Assert.Equal(["click #a", "force-click #a"], page.Gestures);
    }



    [Fact]
    public async Task ClickAsync_when_the_element_is_missing_returns_false_and_records_nothing()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add("#a");

        Assert.False(await page.ClickAsync("#a", force: false, CancellationToken.None));
        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ClickAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ScriptedBookingPage().ClickAsync("#a", force: false, Cancelled));
    }



    [Fact]
    public async Task HoverAsync_when_the_element_is_there_records_it()
    {
        var page = new ScriptedBookingPage();

        Assert.True(await page.HoverAsync("#a", CancellationToken.None));
        Assert.Equal(["hover #a"], page.Gestures);
    }



    [Fact]
    public async Task TypeAsync_when_the_field_is_there_records_the_text()
    {
        var page = new ScriptedBookingPage();

        Assert.True(await page.TypeAsync("#city", "PHL", CancellationToken.None));
        Assert.Equal(["type #city=PHL"], page.Gestures);
    }



    [Fact]
    public async Task PressAsync_when_asked_records_the_key()
    {
        var page = new ScriptedBookingPage();

        await page.PressAsync("Enter", CancellationToken.None);

        Assert.Equal(["press Enter"], page.Gestures);
    }



    [Fact]
    public async Task ClickAtAsync_when_asked_records_the_point()
    {
        var page = new ScriptedBookingPage();

        await page.ClickAtAsync(10, 20, CancellationToken.None);

        Assert.Equal(["click-at 10,20"], page.Gestures);
    }



    [Fact]
    public async Task ReadAsync_when_no_answer_is_set_returns_null()
    {
        Assert.Null(await new ScriptedBookingPage().ReadAsync("() => 1", CancellationToken.None));
    }



    [Fact]
    public async Task ReadAsync_when_answers_are_set_gives_each_once_then_repeats_the_last()
    {
        var page = new ScriptedBookingPage();
        page.Answer("() => state", "empty", "shown");

        Assert.Equal("empty", await page.ReadAsync("() => state", CancellationToken.None));
        Assert.Equal("shown", await page.ReadAsync("() => state", CancellationToken.None));
        Assert.Equal("shown", await page.ReadAsync("() => state", CancellationToken.None));
    }



    [Fact]
    public async Task ReadAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ScriptedBookingPage().ReadAsync("() => 1", Cancelled));
    }



    [Fact]
    public void Answer_when_given_no_answers_throws()
    {
        var page = new ScriptedBookingPage();

        Assert.Throws<ArgumentNullException>(() => page.Answer("() => 1", null!));
        Assert.Throws<ArgumentException>(() => page.Answer("() => 1"));
    }



    [Fact]
    public async Task PauseAsync_when_asked_adds_up_without_waiting()
    {
        var page = new ScriptedBookingPage();

        await page.PauseAsync(TimeSpan.FromHours(1), CancellationToken.None);
        await page.PauseAsync(TimeSpan.FromHours(2), CancellationToken.None);

        Assert.Equal(TimeSpan.FromHours(3), page.Paused);
    }



    [Fact]
    public async Task PauseAsync_when_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new ScriptedBookingPage().PauseAsync(TimeSpan.Zero, Cancelled));
    }



    [Fact]
    public async Task AfterGesture_when_set_sees_each_gesture_after_it_is_recorded()
    {
        var page = new ScriptedBookingPage();
        var seen = new List<string>();
        page.AfterGesture = (current, gesture) => seen.Add($"{current.Gestures.Count}:{gesture}");

        await page.PressAsync("Enter", CancellationToken.None);
        await page.ClickAsync("#a", force: false, CancellationToken.None);

        Assert.Equal(["1:press Enter", "2:click #a"], seen);
    }
}
