using System.Runtime.CompilerServices;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Lookups;
using Wolfgang.Barefoot.Obe.Selectors;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Lookups;

/// <summary>
/// Filling in the Vacation form, gesture by gesture, on a page with no browser behind it.
/// </summary>
public sealed class VacationFormTests
{
    private static readonly Uri Form = new("https://booking.example.com/room/");

    private static readonly DateOnly CheckIn = new(2026, 8, 9);

    private static readonly DateOnly CheckOut = new(2026, 8, 14);



    [Theory]
    [InlineData(403)]
    [InlineData(429)]
    public async Task OpenAsync_when_the_site_refuses_throws_site_blocked(int status)
    {
        var page = new ScriptedBookingPage { Status = status };

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => VacationForm.OpenAsync(page, Form, CancellationToken.None));

        Assert.Equal(AbortKind.SiteBlocked, thrown.Kind);
        Assert.Equal($"The booking site answered {status} and refused the scraper.", thrown.Message);
    }



    [Theory]
    [InlineData(400)]
    [InlineData(503)]
    public async Task OpenAsync_when_the_site_answers_an_error_throws_site_not_responding(int status)
    {
        var page = new ScriptedBookingPage { Status = status };

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => VacationForm.OpenAsync(page, Form, CancellationToken.None));

        Assert.Equal(AbortKind.SiteNotResponding, thrown.Kind);
        Assert.Equal($"The booking site answered {status} and did not serve the Vacation form.", thrown.Message);
    }



    [Theory]
    [InlineData(200)]
    [InlineData(399)]
    [InlineData(null)]
    public async Task OpenAsync_when_the_form_loads_waits_for_the_resort_list(int? status)
    {
        var page = new ScriptedBookingPage { Status = status };

        await VacationForm.OpenAsync(page, Form, CancellationToken.None);

        Assert.Equal(["go /room/", "wait-script the resort list"], page.Gestures);
        Assert.Equal(VacationForm.LoadSettle, page.Paused);
    }



    [Fact]
    public async Task ChooseResortAsync_when_the_list_has_no_such_resort_returns_false()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.ResortOption("SLU"));

        Assert.False(await VacationForm.ChooseResortAsync(page, "SLU", CancellationToken.None));

        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ChooseResortAsync_when_the_list_has_the_resort_chooses_it()
    {
        var page = new ScriptedBookingPage();

        Assert.True(await VacationForm.ChooseResortAsync(page, "SLU", CancellationToken.None));

        Assert.Equal([$"select {ObeSelectors.ResortSelect}=SLU"], page.Gestures);
        Assert.Equal(VacationForm.Settle, page.Paused);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_calendar_works_picks_both_days_and_keeps_the_check_out()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "shown");

        await VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None);

        Assert.Equal
        (
            [
                $"click {ObeSelectors.CheckInField}",
                "press Enter",
                $"force-click {ObeSelectors.CalendarCell(CheckIn)}",
                $"hover {ObeSelectors.CalendarCell(CheckOut)}",
                $"click {ObeSelectors.CalendarCell(CheckOut)}",
            ],
            page.Gestures
        );
        Assert.Equal(VacationForm.Settle * 3 + VacationForm.Transition, page.Paused);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_calendar_opens_on_the_second_try_goes_on()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "shown");
        var cell = ObeSelectors.VisibleCalendarCell(CheckIn);
        page.Missing.Add(cell);
        var presses = new StrongBox<int>(0);
        page.AfterGesture = (current, gesture) =>
        {
            if (string.Equals(gesture, "press Enter", StringComparison.Ordinal) && ++presses.Value == 2)
            {
                current.Missing.Remove(cell);
            }
        };

        await VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None);

        Assert.Equal(2, page.Gestures.Count(gesture => string.Equals(gesture, "press Enter", StringComparison.Ordinal)));
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_calendar_never_opens_throws_after_every_try()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.VisibleCalendarCell(CheckIn));

        var thrown = await Assert.ThrowsAsync<BookingSiteException>
        (
            () => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None)
        );

        Assert.Equal("The calendar did not open on 2026-08-09 after 4 tries.", thrown.Message);
        Assert.Equal(VacationForm.OpenAttempts, page.Gestures.Count(gesture => string.Equals(gesture, "press Enter", StringComparison.Ordinal)));
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_in_field_is_missing_presses_nothing_and_throws()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.CheckInField);
        page.Missing.Add(ObeSelectors.VisibleCalendarCell(CheckIn));

        await Assert.ThrowsAsync<BookingSiteException>(() => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None));

        Assert.Empty(page.Gestures);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_in_day_cannot_be_clicked_throws()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.CalendarCell(CheckIn));

        var thrown = await Assert.ThrowsAsync<BookingSiteException>
        (
            () => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None)
        );

        Assert.Equal("The calendar shows no day 2026-08-09 to check in.", thrown.Message);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_out_day_is_missing_throws()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.CalendarCell(CheckOut));

        var thrown = await Assert.ThrowsAsync<BookingSiteException>
        (
            () => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None)
        );

        Assert.Equal("The calendar shows no day 2026-08-14 to check out.", thrown.Message);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_out_shows_after_a_click_outside_stops_there()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "empty", "shown");

        await VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None);

        Assert.Equal($"click-at {VacationForm.OutsideX},{VacationForm.OutsideY}", page.Gestures[^1]);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_out_shows_only_after_escape_presses_it()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "empty", "empty", "shown");

        await VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None);

        Assert.Equal(["click-at 1150,150", "press Escape"], page.Gestures.TakeLast(2));
        Assert.Equal(VacationForm.Settle * 5 + VacationForm.Transition, page.Paused);
    }



    [Fact]
    public async Task ChooseDatesAsync_when_the_check_out_never_shows_throws()
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, "empty");

        var thrown = await Assert.ThrowsAsync<BookingSiteException>
        (
            () => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None)
        );

        Assert.Equal("The form does not show the check-out 2026-08-14 after the calendar closed.", thrown.Message);
    }



    [Theory]
    [InlineData("missing")]
    [InlineData(null)]
    public async Task ChooseDatesAsync_when_there_is_no_dates_form_throws(string? state)
    {
        var page = new ScriptedBookingPage();
        page.Answer(ObeScripts.CheckOutState, state);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>
        (
            () => VacationForm.ChooseDatesAsync(page, CheckIn, CheckOut, CancellationToken.None)
        );

        Assert.Equal("The Vacation form has no dates form.", thrown.Message);
    }



    [Fact]
    public async Task DeclineFlightsAsync_when_the_choice_is_there_clicks_it()
    {
        var page = new ScriptedBookingPage();

        await VacationForm.DeclineFlightsAsync(page, CancellationToken.None);

        Assert.Equal([$"click {ObeSelectors.NoFlightsChoice}"], page.Gestures);
        Assert.Equal(VacationForm.Settle, page.Paused);
    }



    [Fact]
    public async Task DeclineFlightsAsync_when_the_choice_is_missing_throws()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.NoFlightsChoice);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => VacationForm.DeclineFlightsAsync(page, CancellationToken.None));

        Assert.Equal("The Vacation form has no choice to go without flights.", thrown.Message);
    }



    [Fact]
    public async Task ContinueAsync_when_the_button_is_there_clicks_it()
    {
        var page = new ScriptedBookingPage();

        await VacationForm.ContinueAsync(page, CancellationToken.None);

        Assert.Equal([$"click {ObeSelectors.ContinueButton}"], page.Gestures);
    }



    [Fact]
    public async Task ContinueAsync_when_the_button_is_missing_throws()
    {
        var page = new ScriptedBookingPage();
        page.Missing.Add(ObeSelectors.ContinueButton);

        var thrown = await Assert.ThrowsAsync<BookingSiteException>(() => VacationForm.ContinueAsync(page, CancellationToken.None));

        Assert.Equal("The Vacation form has no Continue button.", thrown.Message);
    }
}
