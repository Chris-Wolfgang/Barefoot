using System.CommandLine;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The verb <c>bf-scraper run [--resume] [--headed]</c> (ADR 0007, ADR 0019): opens the booking site,
/// works a new run, or the last unfinished one, through the API and says how it ended.
/// </summary>
internal static class RunCommand
{
    /// <summary>What the verb says when this build has no way to the booking site.</summary>
    internal const string NoSite =
        "This build of bf-scraper has no booking-site adapter wired in, so it cannot do a lookup. Nothing was started.";

    /// <summary>What <c>--resume</c> says when there is no unfinished run (ADR 0019 §2).</summary>
    internal const string NothingToResume = "There is no unfinished run to resume.";



    /// <summary>
    /// The script, beside <c>bf-scraper</c>, that installs the Chromium its Playwright version drives.
    /// </summary>
    internal static string InstallScript => Path.Combine(AppContext.BaseDirectory, "playwright.ps1");



    /// <summary>
    /// Makes the verb.
    /// </summary>
    /// <param name="api">How the verb reaches the API.</param>
    /// <param name="openSite">Opens the site the lookups are done on, or <see langword="null"/> when this build has none.</param>
    /// <param name="worker">The name the claims are made under.</param>
    /// <param name="clock">The clock the pauses between lookups wait on.</param>
    /// <param name="log">Where each lookup is logged.</param>
    public static Command Create(ApiConnection api, SiteOpener? openSite, string worker, TimeProvider clock, ILogger log)
    {
        var resume = new Option<bool>("--resume")
        {
            Description = "Goes on with the last run that did not succeed, claiming only what it still lacks. Does nothing when there is none.",
        };

        var headed = new Option<bool>("--headed")
        {
            Description = "Shows Chromium's window while it works. Without it Chromium runs headless.",
        };

        var command = new Command("run", "Starts a run and does its lookups on the booking site, reporting each to the API. Ctrl+C stops after the current lookup; a second Ctrl+C stops at once.")
        {
            resume,
            headed,
        };

        command.SetAction
        (
            async (parsed, stop) =>
            {
                var streams = parsed.InvocationConfiguration;
                if (openSite is null)
                {
                    await streams
                        .Error
                        .WriteLineAsync(NoSite)
                        .ConfigureAwait(false);

                    return (int)ExitCode.Failed;
                }

                return await RunAsync
                    (
                        api,
                        token => OpenAsync(openSite, parsed.GetValue(headed), streams, token),
                        (runs, site) => new RunWorker(runs, site, worker, clock, log),
                        parsed.GetValue(resume),
                        streams,
                        stop
                    )
                    .ConfigureAwait(false);
            }
        );

        return command;
    }



    /// <summary>
    /// What the verb says when Chromium would not start: the first line of Playwright's reason and
    /// how to install Chromium.
    /// </summary>
    /// <param name="reason">Playwright's message.</param>
    internal static string ChromiumNotStarted(string reason)
    {
        var firstLine = reason
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        return $"Chromium could not be started, so no run was started: {firstLine} If Chromium is not installed, install it once with: pwsh \"{InstallScript}\" install chromium";
    }



    /// <summary>
    /// Opens the site.
    /// </summary>
    /// <returns>The site, or <see langword="null"/> when Chromium would not start, which has been said.</returns>
    private static async Task<ILookupSite?> OpenAsync(SiteOpener openSite, bool headed, InvocationConfiguration streams, CancellationToken stop)
    {
        try
        {
            return await openSite(headed, stop).ConfigureAwait(false);
        }
        catch (PlaywrightException failure)
        {
            await streams
                .Error
                .WriteLineAsync(ChromiumNotStarted(failure.Message))
                .ConfigureAwait(false);

            return null;
        }
    }



    /// <summary>
    /// Opens the site once the API has answered with this build's contract, and works the run. The
    /// site opens before the run starts, so a Chromium that will not start leaves no run behind. The
    /// calls to the API are not cancelled by the operator's stop: what was found is still reported
    /// (Barefoot#87). Only the site and the pauses watch it.
    /// </summary>
    private static Task<int> RunAsync
    (
        ApiConnection api,
        Func<CancellationToken, Task<ILookupSite?>> open,
        Func<IRunService, ILookupSite, RunWorker> worker,
        bool resume,
        InvocationConfiguration streams,
        CancellationToken stop
    )
    {
        return api
            .RunAsync
            (
                streams,
                async (client, _) =>
                {
                    var site = await open(stop).ConfigureAwait(false);
                    if (site is null)
                    {
                        return (int)ExitCode.Failed;
                    }

                    var report = await worker(client.Runs, site)
                        .RunAsync(resume, stop)
                        .ConfigureAwait(false);

                    await streams
                        .Output
                        .WriteLineAsync(report?.Text() ?? NothingToResume)
                        .ConfigureAwait(false);

                    return (int)(report?.ExitCode ?? ExitCode.Ok);
                },
                CancellationToken.None
            );
    }
}
