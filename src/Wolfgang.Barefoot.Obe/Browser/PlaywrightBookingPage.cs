using System.Globalization;
using Microsoft.Playwright;

namespace Wolfgang.Barefoot.Obe.Browser;

/// <summary>
/// <see cref="IBookingPage"/> on a Playwright page. Each member is one Playwright call, made under
/// a time limit and the operator's cancellation; running out of time leaves as a new
/// <see cref="TimeoutException"/> that names what was waited for.
/// </summary>
/// <remarks>
/// Every call is bounded twice: by Playwright's own timeout, which also stops the work inside the
/// browser, and by the wait on the task, which holds whatever Playwright does. A test can see only
/// the second, so the Playwright timeouts are left out of mutation testing.
/// </remarks>
internal sealed class PlaywrightBookingPage : IBookingPage
{
    /// <summary>
    /// The pause between two keys typed, as a person types.
    /// </summary>
    internal const int KeyDelayMs = 120;

    private readonly TimeSpan _actionTimeout;



    /// <summary>
    /// Wraps a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="actionTimeout">How long one gesture may take.</param>
    internal PlaywrightBookingPage(IPage page, TimeSpan actionTimeout)
    {
        Page = page;
        _actionTimeout = actionTimeout;
    }



    /// <summary>
    /// The Playwright page.
    /// </summary>
    internal IPage Page { get; }



    /// <inheritdoc/>
    public async Task<int?> GoToAsync(Uri address, TimeSpan limit, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(address);

        // Stryker disable once Initializer,Boolean : see the remarks, and the load state is the default's too; which context the rest resumes on (ConfigureAwait) changes nothing a test can see.
        var response = await LimitAsync
        (
            $"the page {address.AbsolutePath}",
            limit,
            () => Page.GotoAsync
            (
                address.AbsoluteUri,
                new PageGotoOptions { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = Milliseconds(limit) }
            ),
            cancellationToken
        )
            .ConfigureAwait(false);

        return response?.Status;
    }



    /// <inheritdoc/>
    public Task WaitForSelectorAsync(string what, string selector, TimeSpan limit, CancellationToken cancellationToken)
    {
        // Stryker disable once Initializer : see the remarks; waiting for a visible element is the default too.
        var options = new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = Milliseconds(limit) };

        return LimitAsync(what, limit, () => FirstVisible(selector).WaitForAsync(options), cancellationToken);
    }



    /// <inheritdoc/>
    public Task WaitForScriptAsync(string what, string script, TimeSpan limit, CancellationToken cancellationToken) =>
        LimitAsync
        (
            what,
            limit,
            // Stryker disable once Initializer : see the remarks.
            () => Page.WaitForFunctionAsync(script, null, new PageWaitForFunctionOptions { Timeout = Milliseconds(limit) }),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task WaitForAddressAsync(string what, string pattern, TimeSpan limit, CancellationToken cancellationToken) =>
        LimitAsync
        (
            what,
            limit,
            // Stryker disable once Initializer : see the remarks.
            () => Page.WaitForURLAsync(pattern, new PageWaitForURLOptions { Timeout = Milliseconds(limit) }),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task<int> CountAsync(string selector, CancellationToken cancellationToken) =>
        LimitAsync(selector, _actionTimeout, () => Page.Locator(selector).CountAsync(), cancellationToken);



    /// <inheritdoc/>
    public Task SelectOptionAsync(string selector, string value, CancellationToken cancellationToken) =>
        LimitAsync
        (
            selector,
            _actionTimeout,
            () => Page
                .Locator(selector)
                .First
                .SelectOptionAsync
                (
                    new SelectOptionValue { Value = value },
                    new LocatorSelectOptionOptions { Force = true, Timeout = Milliseconds(_actionTimeout) }
                ),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task<bool> ClickAsync(string selector, bool force, CancellationToken cancellationToken) =>
        OnFirstVisibleAsync
        (
            selector,
            target => target.ClickAsync(new LocatorClickOptions { Force = force, Timeout = Milliseconds(_actionTimeout) }),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task<bool> HoverAsync(string selector, CancellationToken cancellationToken) =>
        OnFirstVisibleAsync
        (
            selector,
            // Stryker disable once Initializer : see the remarks.
            target => target.HoverAsync(new LocatorHoverOptions { Timeout = Milliseconds(_actionTimeout) }),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task<bool> TypeAsync(string selector, string text, CancellationToken cancellationToken) =>
        OnFirstVisibleAsync
        (
            selector,
            async target =>
            {
                // Stryker disable once Initializer,Boolean : see the remarks; and which context the rest resumes on (ConfigureAwait) changes nothing a test can see.
                await target.ClickAsync(new LocatorClickOptions { Timeout = Milliseconds(_actionTimeout) }).ConfigureAwait(false);
                // Stryker disable once Initializer,Boolean : the pause between keys is for the site's suggestions, which a served page does not have, and the timeout, see the remarks; ConfigureAwait changes nothing a test can see.
                await target
                    .PressSequentiallyAsync
                    (
                        text,
                        new LocatorPressSequentiallyOptions { Delay = KeyDelayMs, Timeout = Milliseconds(_actionTimeout) }
                    )
                    .ConfigureAwait(false);
            },
            cancellationToken
        );



    /// <inheritdoc/>
    public Task PressAsync(string key, CancellationToken cancellationToken) =>
        LimitAsync(key, _actionTimeout, () => Page.Keyboard.PressAsync(key), cancellationToken);



    /// <inheritdoc/>
    public Task ClickAtAsync(int x, int y, CancellationToken cancellationToken) =>
        LimitAsync
        (
            string.Create(CultureInfo.InvariantCulture, $"a click at {x}, {y}"),
            _actionTimeout,
            () => Page.Mouse.ClickAsync(x, y),
            cancellationToken
        );



    /// <inheritdoc/>
    public Task<string?> ReadAsync(string script, CancellationToken cancellationToken) =>
        LimitAsync("a script", _actionTimeout, () => Page.EvaluateAsync<string?>(script), cancellationToken);



    /// <inheritdoc/>
    public Task PauseAsync(TimeSpan duration, CancellationToken cancellationToken) =>
        Task.Delay(duration, cancellationToken);



    private static float Milliseconds(TimeSpan limit) => (float)limit.TotalMilliseconds;



    private static Task LimitAsync(string what, TimeSpan limit, Func<Task> run, CancellationToken cancellationToken) =>
        LimitAsync
        (
            what,
            limit,
            async () =>
            {
                // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
                await run().ConfigureAwait(false);
                // Stryker disable once Boolean : the value only carries the completion and is dropped.
                return true;
            },
            cancellationToken
        );



    private static async Task<T> LimitAsync<T>(string what, TimeSpan limit, Func<Task<T>> run, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            return await run().WaitAsync(limit, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException exception)
        {
            throw new TimeoutException($"Waited {limit.TotalSeconds:0.#} s for {what}.", exception);
        }
    }



    private ILocator FirstVisible(string selector) =>
        Page
            .Locator(selector)
            .Filter(new LocatorFilterOptions { Visible = true })
            .First;



    private async Task<bool> OnFirstVisibleAsync(string selector, Func<ILocator, Task> act, CancellationToken cancellationToken)
    {
        var target = FirstVisible(selector);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        if (await LimitAsync(selector, _actionTimeout, target.CountAsync, cancellationToken).ConfigureAwait(false) == 0)
        {
            return false;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await LimitAsync(selector, _actionTimeout, () => act(target), cancellationToken).ConfigureAwait(false);

        return true;
    }
}
