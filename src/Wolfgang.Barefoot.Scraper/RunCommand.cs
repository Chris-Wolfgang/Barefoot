using System.CommandLine;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The verb <c>bf-scraper run [--resume]</c> (ADR 0007, ADR 0019): works a new run, or the last
/// unfinished one, through the API and says how it ended.
/// </summary>
internal static class RunCommand
{
    /// <summary>What the verb says when this build has no way to the booking site.</summary>
    internal const string NoSite =
        "This build of bf-scraper has no booking-site adapter wired in, so it cannot do a lookup. Nothing was started.";

    /// <summary>What <c>--resume</c> says when there is no unfinished run (ADR 0019 §2).</summary>
    internal const string NothingToResume = "There is no unfinished run to resume.";



    /// <summary>
    /// Makes the verb.
    /// </summary>
    /// <param name="api">How the verb reaches the API.</param>
    /// <param name="site">Does the lookups, or <see langword="null"/> when this build has none.</param>
    /// <param name="worker">The name the claims are made under.</param>
    /// <param name="clock">The clock the pauses between lookups wait on.</param>
    /// <param name="log">Where each lookup is logged.</param>
    public static Command Create(ApiConnection api, ILookupSite? site, string worker, TimeProvider clock, ILogger log)
    {
        var resume = new Option<bool>("--resume")
        {
            Description = "Goes on with the last run that did not succeed, claiming only what it still lacks. Does nothing when there is none.",
        };

        var command = new Command("run", "Starts a run and does its lookups on the booking site, reporting each to the API. Ctrl+C stops after the current lookup; a second Ctrl+C stops at once.")
        {
            resume,
        };

        command.SetAction
        (
            async (parsed, stop) =>
            {
                var streams = parsed.InvocationConfiguration;
                if (site is null)
                {
                    await streams
                        .Error
                        .WriteLineAsync(NoSite)
                        .ConfigureAwait(false);

                    return (int)ExitCode.Failed;
                }

                // The calls to the API are not cancelled by the operator's stop: what was found is
                // still reported (Barefoot#87). Only the site and the pauses watch it.
                return await api
                    .RunAsync
                    (
                        streams,
                        async (client, _) =>
                        {
                            var report = await new RunWorker(client.Runs, site, worker, clock, log)
                                .RunAsync(parsed.GetValue(resume), stop)
                                .ConfigureAwait(false);

                            await streams
                                .Output
                                .WriteLineAsync(report?.Text() ?? NothingToResume)
                                .ConfigureAwait(false);

                            return (int)(report?.ExitCode ?? ExitCode.Ok);
                        },
                        CancellationToken.None
                    )
                    .ConfigureAwait(false);
            }
        );

        return command;
    }
}
