using System.Runtime.CompilerServices;
using Microsoft.Playwright;
using Wolfgang.Barefoot.Obe.Browser;

namespace Wolfgang.Barefoot.Obe.Tests.Unit.Browser;

/// <summary>
/// Starting Chromium, handing out the one page of a run and closing cleanly. Every browser here is
/// headless and opens no address. They are in the Chromium collection so that the browsers they
/// start do not run beside the tests that time gestures.
/// </summary>
[Collection(ChromiumCollection.Name)]
public sealed class BookingBrowserTests
{
    private static readonly BrowserOptions Headless = new(Headless: true);



    [Fact]
    public async Task LaunchAsync_when_given_no_options_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => BookingBrowser.LaunchAsync(null!, CancellationToken.None));
    }



    [Fact]
    public async Task LaunchAsync_when_given_no_preparation_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => BookingBrowser.LaunchAsync(Headless, null!, CancellationToken.None));
    }



    [Fact]
    public async Task LaunchAsync_when_the_action_timeout_is_zero_throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>
        (
            () => BookingBrowser.LaunchAsync(Headless with { ActionTimeout = TimeSpan.Zero }, CancellationToken.None)
        );
    }



    [Fact]
    public async Task LaunchAsync_when_the_operator_has_cancelled_throws()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BookingBrowser.LaunchAsync(Headless, new CancellationToken(canceled: true)));
    }



    [Fact]
    public async Task LaunchAsync_when_the_program_does_not_exist_throws_the_launch_error()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "chrome.exe");

        await Assert.ThrowsAsync<PlaywrightException>
        (
            () => BookingBrowser.LaunchAsync(Headless with { ExecutablePath = missing }, CancellationToken.None)
        );
    }



    [Fact]
    public async Task PageAsync_when_asked_twice_returns_the_same_page()
    {
        await using var browser = await BookingBrowser.LaunchAsync(Headless, CancellationToken.None);

        var first = await browser.PageAsync(CancellationToken.None);
        var second = await browser.PageAsync(CancellationToken.None);

        Assert.Same(first, second);
    }



    [Fact]
    public async Task PageAsync_when_the_page_has_closed_opens_a_new_visit()
    {
        var prepared = new StrongBox<int>(0);
        await using var browser = await BookingBrowser.LaunchAsync
        (
            Headless,
            _ =>
            {
                prepared.Value++;
                return Task.CompletedTask;
            },
            CancellationToken.None
        );

        var first = await browser.PageAsync(CancellationToken.None);
        await ((PlaywrightBookingPage)first).Page.CloseAsync();
        var second = await browser.PageAsync(CancellationToken.None);

        Assert.NotSame(first, second);
        Assert.Equal(2, prepared.Value);
    }



    [Fact]
    public async Task PageAsync_when_the_operator_has_cancelled_throws()
    {
        await using var browser = await BookingBrowser.LaunchAsync(Headless, CancellationToken.None);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => browser.PageAsync(new CancellationToken(canceled: true)));
    }



    [Fact]
    public async Task PageAsync_when_the_browser_is_closed_throws()
    {
        var browser = await BookingBrowser.LaunchAsync(Headless, CancellationToken.None);
        await browser.PageAsync(CancellationToken.None);
        await browser.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => browser.PageAsync(CancellationToken.None));
    }



    [Fact]
    public async Task DisposeAsync_when_called_twice_closes_once()
    {
        var browser = await BookingBrowser.LaunchAsync(Headless, CancellationToken.None);

        await browser.DisposeAsync();
        await browser.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => browser.PageAsync(CancellationToken.None));
    }
}
