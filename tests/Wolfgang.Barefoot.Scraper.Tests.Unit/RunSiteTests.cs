using System.Runtime.CompilerServices;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// How <c>bf-scraper run</c> opens the booking site: headless unless <c>--headed</c>, only once the API
/// has answered, and with a sentence saying how to install Chromium when it will not start.
/// </summary>
public sealed class RunSiteTests
{
    private static readonly IConfiguration Configured = ScraperRun.Configuration(("Api:BaseUrl", RunApi.Root.AbsoluteUri));



    [Theory]
    [InlineData(new[] { "run" }, false)]
    [InlineData(new[] { "run", "--headed" }, true)]
    public async Task RunAsync_when_the_site_opens_opens_it_headless_unless_asked_for_a_window(string[] args, bool headed)
    {
        using var api = new RunApi();
        var asked = new StrongBox<bool?>(null);

        var run = await ScraperRun.StartAsync
        (
            args,
            Configured,
            network: api.Network,
            openSite: (window, _) =>
            {
                asked.Value = window;

                return Task.FromResult<ILookupSite>(ScriptedLookupSite.FindingNothing());
            }
        );

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(headed, asked.Value);
    }



    [Fact]
    public async Task RunAsync_when_chromium_does_not_start_says_how_to_install_it_and_starts_no_run()
    {
        using var api = new RunApi();

        var run = await ScraperRun.StartAsync
        (
            ["run"],
            Configured,
            network: api.Network,
            openSite: (_, _) => throw new PlaywrightException("Executable doesn't exist at C:\\chromium\\chrome.exe\nLooks like Playwright was just installed.")
        );

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal(RunCommand.ChromiumNotStarted("Executable doesn't exist at C:\\chromium\\chrome.exe") + Environment.NewLine, run.Error);
        Assert.Equal(["GET version"], api.Calls);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_describes_the_window_option()
    {
        var run = await ScraperRun.StartAsync(["run", "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("--headed", run.Output, StringComparison.Ordinal);
        Assert.Contains("Shows Chromium's window while it works. Without it Chromium runs headless.", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public void ChromiumNotStarted_when_the_reason_has_several_lines_keeps_the_first_and_names_the_install_script()
    {
        Assert.Equal
        (
            $"Chromium could not be started, so no run was started: Executable doesn't exist. If Chromium is not installed, install it once with: pwsh \"{Path.Combine(AppContext.BaseDirectory, "playwright.ps1")}\" install chromium",
            RunCommand.ChromiumNotStarted("\n  Executable doesn't exist.  \r\nLooks like Playwright was just installed.")
        );
    }



    [Fact]
    public void ChromiumNotStarted_when_there_is_no_reason_still_says_how_to_install_it()
    {
        Assert.StartsWith
        (
            "Chromium could not be started, so no run was started:  If Chromium is not installed",
            RunCommand.ChromiumNotStarted(string.Empty),
            StringComparison.Ordinal
        );
    }



    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void BrowserFor_when_asked_for_a_window_or_not_runs_headless_only_without_one(bool headed, bool headless)
    {
        Assert.Equal(headless, Program.BrowserFor(headed).Headless);
    }



    [Fact]
    public async Task OpenSite_when_the_operator_has_already_stopped_starts_no_browser()
    {
        await using var opened = new OpenedSites();

        await Assert.ThrowsAnyAsync<OperationCanceledException>
        (
            () => Program.OpenSite(opened)(false, new CancellationToken(canceled: true))
        );
    }
}
