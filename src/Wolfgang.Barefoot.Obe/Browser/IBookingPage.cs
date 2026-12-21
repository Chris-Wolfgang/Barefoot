namespace Wolfgang.Barefoot.Obe.Browser;

/// <summary>
/// The gestures and reads a lookup makes on the booking site's page, and nothing else: the thin
/// layer between Obe's lookups and Playwright, so that a lookup is tested without a browser.
/// Selectors are Playwright selectors, all of them from <c>ObeSelectors</c>.
/// </summary>
/// <remarks>
/// A wait that runs out of time throws <see cref="TimeoutException"/> naming what was waited for;
/// the operator's cancellation throws <see cref="OperationCanceledException"/>. Every gesture acts on
/// the first visible match, because the site renders most controls twice and the first copy is
/// usually the hidden one (docs/API-NOTES.md, "The Vacation form").
/// </remarks>
public interface IBookingPage
{
    /// <summary>
    /// Opens an address and waits until its document has loaded.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="limit">How long it may take.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The HTTP status of the answer, or <see langword="null"/> when there was none.</returns>
    /// <exception cref="TimeoutException">The page did not load within <paramref name="limit"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<int?> GoToAsync(Uri address, TimeSpan limit, CancellationToken cancellationToken);



    /// <summary>
    /// Waits until a visible element matches a selector.
    /// </summary>
    /// <param name="what">What is waited for, for the timeout's message, for example <c>the room list</c>.</param>
    /// <param name="selector">The selector.</param>
    /// <param name="limit">How long it may take.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the element is visible.</returns>
    /// <exception cref="TimeoutException">No such element became visible within <paramref name="limit"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task WaitForSelectorAsync(string what, string selector, TimeSpan limit, CancellationToken cancellationToken);



    /// <summary>
    /// Waits until a script run in the page returns a true value.
    /// </summary>
    /// <param name="what">What is waited for, for the timeout's message.</param>
    /// <param name="script">The script, a function of no arguments.</param>
    /// <param name="limit">How long it may take.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the script returns a true value.</returns>
    /// <exception cref="TimeoutException">The script did not return a true value within <paramref name="limit"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task WaitForScriptAsync(string what, string script, TimeSpan limit, CancellationToken cancellationToken);



    /// <summary>
    /// Waits until the page's address matches a pattern, such as <c>**/room-details/**</c>.
    /// </summary>
    /// <param name="what">What is waited for, for the timeout's message.</param>
    /// <param name="pattern">The pattern, with <c>*</c> for any text within a segment and <c>**</c> for any text.</param>
    /// <param name="limit">How long it may take.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the address matches.</returns>
    /// <exception cref="TimeoutException">The address did not match within <paramref name="limit"/>.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task WaitForAddressAsync(string what, string pattern, TimeSpan limit, CancellationToken cancellationToken);



    /// <summary>
    /// Counts the elements, visible or not, that match a selector.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>How many match.</returns>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<int> CountAsync(string selector, CancellationToken cancellationToken);



    /// <summary>
    /// Chooses an option of the first <c>select</c> that matches a selector, by the option's value.
    /// The list is chosen from directly, as the site hides it behind a styled copy.
    /// </summary>
    /// <param name="selector">The selector of the list.</param>
    /// <param name="value">The option's value.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the option is chosen.</returns>
    /// <exception cref="TimeoutException">The list, or that option, was not there to choose in time.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task SelectOptionAsync(string selector, string value, CancellationToken cancellationToken);



    /// <summary>
    /// Clicks the first visible element that matches a selector.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="force">
    /// <see langword="true"/> to click without waiting for the element to be still and uncovered,
    /// for a control the site keeps animating.
    /// </param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns><see langword="false"/> when no visible element matched, and nothing was clicked.</returns>
    /// <exception cref="TimeoutException">The element could not be clicked in time.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<bool> ClickAsync(string selector, bool force, CancellationToken cancellationToken);



    /// <summary>
    /// Moves the mouse over the first visible element that matches a selector.
    /// </summary>
    /// <param name="selector">The selector.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns><see langword="false"/> when no visible element matched.</returns>
    /// <exception cref="TimeoutException">The element could not be hovered in time.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<bool> HoverAsync(string selector, CancellationToken cancellationToken);



    /// <summary>
    /// Clicks the first visible field that matches a selector and types into it a key at a time, as
    /// a person would, so that the site's suggestions follow.
    /// </summary>
    /// <param name="selector">The selector of the field.</param>
    /// <param name="text">What to type.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns><see langword="false"/> when no visible field matched.</returns>
    /// <exception cref="TimeoutException">The field could not be typed into in time.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<bool> TypeAsync(string selector, string text, CancellationToken cancellationToken);



    /// <summary>
    /// Presses a key in whatever has the focus, for example <c>Enter</c> or <c>Escape</c>.
    /// </summary>
    /// <param name="key">The key's name.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the key is pressed.</returns>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task PressAsync(string key, CancellationToken cancellationToken);



    /// <summary>
    /// Clicks a point of the page, for example to close a calendar by clicking outside it.
    /// </summary>
    /// <param name="x">Pixels from the left of the window.</param>
    /// <param name="y">Pixels from the top of the window.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the point is clicked.</returns>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task ClickAtAsync(int x, int y, CancellationToken cancellationToken);



    /// <summary>
    /// Runs a script in the page that returns a text, such as the texts of every room card as JSON.
    /// </summary>
    /// <param name="script">The script, a function of no arguments.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>The text, or <see langword="null"/> when the script returned none.</returns>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task<string?> ReadAsync(string script, CancellationToken cancellationToken);



    /// <summary>
    /// Waits a fixed time for the page to settle, such as a calendar's opening animation.
    /// </summary>
    /// <param name="duration">How long.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>A task that completes when the time has passed.</returns>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    Task PauseAsync(TimeSpan duration, CancellationToken cancellationToken);
}
