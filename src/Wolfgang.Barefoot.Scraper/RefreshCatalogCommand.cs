using System.CommandLine;
using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Playwright;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Obe.Catalog;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The verb <c>bf-scraper refresh-catalog [--headed]</c> (ADR 0007, ADR 0017): reads the airport and
/// resort lists from one load of the booking site's Vacation page, posts the airports and then the
/// resorts to the API, and says what each changed.
/// </summary>
/// <remarks>
/// Exit codes: <see cref="ExitCode.Ok"/>; <see cref="ExitCode.Partial"/> when the API left some
/// entries untouched, each logged as a warning; <see cref="ExitCode.Refused"/> when the API refused a
/// snapshot (422, ADR 0017 §6), after which nothing more is posted; <see cref="ExitCode.Failed"/>
/// when Chromium failed or the page did not read, before anything was posted; and the API's own
/// codes through <see cref="ApiConnection"/>.
/// </remarks>
internal static class RefreshCatalogCommand
{
    /// <summary>What the verb says when this build has no way to the booking site.</summary>
    internal const string NoSite =
        "This build of bf-scraper has no booking-site adapter wired in, so it cannot read the catalog. Nothing was posted.";



    /// <summary>
    /// Makes the verb.
    /// </summary>
    /// <param name="api">How the verb reaches the API.</param>
    /// <param name="readCatalog">Reads the lists from the site, or <see langword="null"/> when this build has no site.</param>
    /// <param name="log">Where the warnings of a snapshot are logged.</param>
    public static Command Create(ApiConnection api, CatalogReader? readCatalog, ILogger log)
    {
        var headed = new Option<bool>("--headed")
        {
            Description = "Shows Chromium's window while it works. Without it Chromium runs headless.",
        };

        var command = new Command("refresh-catalog", "Reads the airport and resort lists from the booking site and posts them to the API, the airports first.")
        {
            headed,
        };

        command.SetAction
        (
            async (parsed, stop) =>
            {
                var streams = parsed.InvocationConfiguration;
                if (readCatalog is null)
                {
                    await streams
                        .Error
                        .WriteLineAsync(NoSite)
                        .ConfigureAwait(false);

                    return (int)ExitCode.Failed;
                }

                return await api
                    .RunAsync
                    (
                        streams,
                        async (client, _) =>
                        {
                            var catalog = await ReadAsync(readCatalog, parsed.GetValue(headed), streams, stop).ConfigureAwait(false);

                            return catalog is null
                                ? (int)ExitCode.Failed
                                : (int)await PostAsync(client.Catalog, catalog, streams, log).ConfigureAwait(false);
                        },
                        CancellationToken.None
                    )
                    .ConfigureAwait(false);
            }
        );

        return command;
    }



    /// <summary>
    /// The line that says what a snapshot changed.
    /// </summary>
    /// <param name="kind">What the snapshot held, such as <c>airports</c>.</param>
    /// <param name="changed">What the API answered.</param>
    internal static string Changed(string kind, CatalogRefreshResponse changed)
    {
        return $"{kind}: {changed.AddedCount} added, {changed.UpdatedCount} updated, {changed.DeactivatedCount} deactivated, {changed.Warnings.Count} left untouched";
    }



    /// <summary>
    /// Reads the lists once the API has answered with this build's contract.
    /// </summary>
    /// <returns>The lists, or <see langword="null"/> when Chromium failed, which has been said.</returns>
    private static async Task<CatalogSnapshots?> ReadAsync(CatalogReader readCatalog, bool headed, InvocationConfiguration streams, CancellationToken stop)
    {
        try
        {
            return await readCatalog(headed, stop).ConfigureAwait(false);
        }
        catch (PlaywrightException failure)
        {
            await streams
                .Error
                .WriteLineAsync(Chromium.Failed("Chromium failed, so nothing was posted", failure.Message))
                .ConfigureAwait(false);

            return null;
        }
    }



    /// <summary>
    /// Posts the airports and then the resorts, so that every resort's gateway airport exists when
    /// the resorts are applied. The calls are not cancelled by the operator's stop: a snapshot is
    /// applied whole or not at all, and the second waits for the first.
    /// </summary>
    private static async Task<ExitCode> PostAsync(ICatalogService catalog, CatalogSnapshots snapshots, InvocationConfiguration streams, ILogger log)
    {
        var posts = new (string Kind, Func<Task<CatalogRefreshResponse>> Post)[]
        {
            ("airports", () => catalog.RefreshAirportsAsync(snapshots.Airports, CancellationToken.None)),
            ("resorts", () => catalog.RefreshResortsAsync(snapshots.Resorts, CancellationToken.None)),
        };

        var exitCode = ExitCode.Ok;
        foreach (var (kind, post) in posts)
        {
            CatalogRefreshResponse changed;
            try
            {
                changed = await post().ConfigureAwait(false);
            }
            catch (ApiCallException refused) when (refused.Status == HttpStatusCode.UnprocessableEntity)
            {
                await streams
                    .Error
                    .WriteLineAsync($"The API refused the {kind} snapshot, so nothing more was posted: {refused.Message}")
                    .ConfigureAwait(false);

                return ExitCode.Refused;
            }

            await streams
                .Output
                .WriteLineAsync(Changed(kind, changed))
                .ConfigureAwait(false);

            foreach (var warning in changed.Warnings)
            {
                log.LogWarning("The {Kind} snapshot left an entry untouched: {Warning}", kind, warning);
                exitCode = ExitCode.Partial;
            }
        }

        return exitCode;
    }
}
