using System.Globalization;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Obe.Browser;
using Wolfgang.Barefoot.Obe.Selectors;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Fills in the Vacation form the way a person does (docs/API-NOTES.md, "The Vacation form"):
/// opens it, chooses the resort, picks the dates on the calendar and chooses flights or none. A
/// control that is not there, or a form that does not show what was chosen, is a
/// <see cref="BookingSiteException"/>: the lookup fails rather than reading the wrong stay.
/// </summary>
internal static class VacationForm
{
    /// <summary>How long the form may take to load.</summary>
    internal static readonly TimeSpan PageLimit = TimeSpan.FromSeconds(45);

    /// <summary>How long the resort list may take to fill in.</summary>
    internal static readonly TimeSpan ResortListLimit = TimeSpan.FromSeconds(25);

    /// <summary>The pause after the form loads, while the site's scripts start.</summary>
    internal static readonly TimeSpan LoadSettle = TimeSpan.FromSeconds(5);

    /// <summary>The pause after a choice, while the form redraws.</summary>
    internal static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(800);

    /// <summary>The calendar's opening animation.</summary>
    internal static readonly TimeSpan Transition = TimeSpan.FromMilliseconds(600);

    /// <summary>The pause on the check-out day before it is clicked: the calendar ends the range at the hovered day.</summary>
    internal static readonly TimeSpan Hover = TimeSpan.FromMilliseconds(300);

    /// <summary>How many times the calendar is asked to open.</summary>
    internal const int OpenAttempts = 4;

    /// <summary>A point outside the calendar, clicked to close it.</summary>
    internal const int OutsideX = 1150;

    /// <summary>A point outside the calendar, clicked to close it.</summary>
    internal const int OutsideY = 150;



    /// <summary>
    /// Opens the form and waits for its resort list.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="address">The form's address.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the form is ready.</returns>
    /// <exception cref="BookingSiteException">The site refused the scraper or answered with an error.</exception>
    public static async Task OpenAsync(IBookingPage page, Uri address, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var status = await page.GoToAsync(address, PageLimit, cancellationToken).ConfigureAwait(false);

        if (status is 403 or 429)
        {
            throw new BookingSiteException(AbortKind.SiteBlocked, Answered(status.Value, "refused the scraper"));
        }

        if (status >= 400)
        {
            throw new BookingSiteException(AbortKind.SiteNotResponding, Answered(status.Value, "did not serve the Vacation form"));
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(LoadSettle, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.WaitForScriptAsync("the resort list", ObeScripts.ResortListReady, ResortListLimit, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Chooses the resort.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="resortCode">The resort's code, already checked by <see cref="ClaimChecks"/>.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns><see langword="false"/> when the resort list does not offer the resort.</returns>
    public static async Task<bool> ChooseResortAsync(IBookingPage page, string resortCode, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (await page.CountAsync(ObeSelectors.ResortOption(resortCode), cancellationToken).ConfigureAwait(false) == 0)
        {
            return false;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.SelectOptionAsync(ObeSelectors.ResortSelect, ObeSelectors.ResortOptionValue(resortCode), cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);

        return true;
    }



    /// <summary>
    /// Picks the check-in and check-out days on the calendar and closes it.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="checkIn">The check-in day.</param>
    /// <param name="checkOut">The check-out day.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the form shows both days.</returns>
    /// <exception cref="BookingSiteException">The calendar did not open, has no such day, or did not keep the check-out.</exception>
    public static async Task ChooseDatesAsync(IBookingPage page, DateOnly checkIn, DateOnly checkOut, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await OpenCalendarAsync(page, checkIn, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Transition, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see; whether the click is forced is pinned by the gestures the tests compare.
        if (!await page.ClickAsync(ObeSelectors.CalendarCell(checkIn), force: true, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException($"The calendar shows no day {Day(checkIn)} to check in.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);

        var end = ObeSelectors.CalendarCell(checkOut);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!await page.HoverAsync(end, cancellationToken).ConfigureAwait(false)
            || !await page.ClickAsync(end, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException($"The calendar shows no day {Day(checkOut)} to check out.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await CloseCalendarAsync(page, checkOut, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Chooses no flights.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the choice is made.</returns>
    /// <exception cref="BookingSiteException">The form has no such choice.</exception>
    public static async Task DeclineFlightsAsync(IBookingPage page, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see; whether the click is forced is pinned by the gestures the tests compare.
        if (!await page.ClickAsync(ObeSelectors.NoFlightsChoice, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException("The Vacation form has no choice to go without flights.");
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);
    }



    /// <summary>
    /// Presses Continue.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when it is pressed.</returns>
    /// <exception cref="BookingSiteException">The form has no Continue button.</exception>
    public static async Task ContinueAsync(IBookingPage page, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see; whether the click is forced is pinned by the gestures the tests compare.
        if (!await page.ClickAsync(ObeSelectors.ContinueButton, force: false, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException("The Vacation form has no Continue button.");
        }
    }



    private static async Task OpenCalendarAsync(IBookingPage page, DateOnly checkIn, CancellationToken cancellationToken)
    {
        var cell = ObeSelectors.VisibleCalendarCell(checkIn);

        for (var attempt = 0; attempt < OpenAttempts; attempt++)
        {
            // A click alone does not open the calendar; Enter on the focused field does.
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see; whether the click is forced is pinned by the gestures the tests compare.
            if (await page.ClickAsync(ObeSelectors.CheckInField, force: false, cancellationToken).ConfigureAwait(false))
            {
                // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
                await page.PressAsync("Enter", cancellationToken).ConfigureAwait(false);
                // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
                await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);
            }

            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            if (await page.CountAsync(cell, cancellationToken).ConfigureAwait(false) > 0)
            {
                return;
            }
        }

        throw new BookingSiteException($"The calendar did not open on {Day(checkIn)} after {OpenAttempts} tries.");
    }



    private static async Task CloseCalendarAsync(IBookingPage page, DateOnly checkOut, CancellationToken cancellationToken)
    {
        // Clicking outside the calendar closes it; Escape is the fallback.
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (await CheckOutShownAsync(page, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.ClickAtAsync(OutsideX, OutsideY, cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (await CheckOutShownAsync(page, cancellationToken).ConfigureAwait(false))
        {
            return;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PressAsync("Escape", cancellationToken).ConfigureAwait(false);
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await page.PauseAsync(Settle, cancellationToken).ConfigureAwait(false);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (!await CheckOutShownAsync(page, cancellationToken).ConfigureAwait(false))
        {
            throw new BookingSiteException($"The form does not show the check-out {Day(checkOut)} after the calendar closed.");
        }
    }



    private static async Task<bool> CheckOutShownAsync(IBookingPage page, CancellationToken cancellationToken)
    {
        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        var state = await page.ReadAsync(ObeScripts.CheckOutState, cancellationToken).ConfigureAwait(false);

        return state switch
        {
            "shown" => true,
            "empty" => false,
            _ => throw new BookingSiteException("The Vacation form has no dates form."),
        };
    }



    private static string Answered(int status, string what) =>
        string.Create(CultureInfo.InvariantCulture, $"The booking site answered {status} and {what}.");



    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
