using System.CommandLine;
using System.Globalization;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// The verb <c>bf digests</c> and its step <c>status</c> (ADR 0006 §5, ADR 0007): lists every digest
/// delivery and where it stands, from the API's list of every owner's digests, reading every page.
/// </summary>
/// <remarks>
/// It reports and does not judge: a delivery that is still pending or that failed is a line like any
/// other, and the verb exits <see cref="ExitCode.Ok"/> once the whole list is written.
/// <c>bf send-digests</c> is the step whose exit code says whether mail went out.
/// </remarks>
internal static class DigestsCommand
{
    /// <summary>
    /// Makes the verb and its step.
    /// </summary>
    /// <param name="api">How the step reaches the API.</param>
    public static Command Create(ApiConnection api)
    {
        return new Command("digests", "Reads the digests the API has stored and sent.")
        {
            Status(api),
        };
    }



    /// <summary>
    /// What <c>status</c> writes for one delivery: one line of tab-separated fields, the delivery's
    /// id, its run, its search, its status, the number of attempts, when it was stored, when it was
    /// last sent (<see cref="SettingsCommand.None"/> when never) and the address.
    /// </summary>
    /// <param name="delivery">The delivery.</param>
    internal static string Line(DigestDeliveryResponse delivery)
    {
        return string.Join
        (
            '\t',
            delivery.Id.ToString(),
            delivery.RunId.ToString(),
            delivery.SearchId.ToString(),
            delivery.Status.ToString(),
            delivery.AttemptCount.ToString(CultureInfo.InvariantCulture),
            delivery.CreatedUtc.ToString("O", CultureInfo.InvariantCulture),
            delivery.SentUtc?.ToString("O", CultureInfo.InvariantCulture) ?? SettingsCommand.None,
            delivery.RecipientAddress
        );
    }



    private static Command Status(ApiConnection api)
    {
        var run = new Option<Guid?>("--run")
        {
            Description = "Only the digests of this run. Without it, every run's digests are listed.",
        };

        var command = new Command("status", "Lists every digest delivery, one to a line: id, run, search, status, attempts, stored at, sent at and address, separated by tabs. Needs the Admin role.")
        {
            run,
        };

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                async (client, cancellation) =>
                {
                    var filter = new DigestFilter(RunId: parsed.GetValue(run));

                    await EveryPage
                        .WriteAsync
                        (
                            parsed.InvocationConfiguration.Output,
                            (page, token) => client.Digests.ListAsync(filter, page, token),
                            Line,
                            cancellation
                        )
                        .ConfigureAwait(false);

                    return (int)ExitCode.Ok;
                },
                cancellationToken
            )
        );

        return command;
    }
}
