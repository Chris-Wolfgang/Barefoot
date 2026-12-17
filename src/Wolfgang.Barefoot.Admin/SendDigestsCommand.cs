using System.CommandLine;
using System.Globalization;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// The verb <c>bf send-digests --run &lt;id&gt;</c> (ADR 0006, ADR 0007): asks the API to mail every
/// digest of the run that is still pending, and says how many were sent and how many failed. The API
/// sends only pending deliveries, so running it again sends nothing twice (ADR 0006).
/// </summary>
internal static class SendDigestsCommand
{
    /// <summary>
    /// Makes the verb.
    /// </summary>
    /// <param name="api">How the verb reaches the API.</param>
    public static Command Create(ApiConnection api)
    {
        var run = new Option<Guid>("--run")
        {
            Description = "The run whose digests are sent.",
            Required = true,
        };

        var command = new Command("send-digests", "Mails every digest of a run that is still waiting to be sent. Safe to run again: it sends nothing twice.")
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
                    var sent = await client
                        .Digests
                        .SendPendingAsync(parsed.GetValue(run), cancellation)
                        .ConfigureAwait(false);

                    await parsed
                        .InvocationConfiguration
                        .Output
                        .WriteLineAsync(Text(sent))
                        .ConfigureAwait(false);

                    return (int)ExitCodeOf(sent);
                },
                cancellationToken
            )
        );

        return command;
    }



    /// <summary>
    /// The exit code of a send: <see cref="ExitCode.Ok"/> when nothing failed, which includes a repeat
    /// that found nothing pending; <see cref="ExitCode.Partial"/> when some were sent and some failed;
    /// <see cref="ExitCode.Failed"/> when every one that was tried failed.
    /// </summary>
    /// <param name="sent">What the API answered.</param>
    internal static ExitCode ExitCodeOf(DigestSendResponse sent)
    {
        if (sent.FailedCount == 0)
        {
            return ExitCode.Ok;
        }

        return sent.SentCount > 0
            ? ExitCode.Partial
            : ExitCode.Failed;
    }



    /// <summary>
    /// What the verb writes: the count sent and the count failed, one to a line.
    /// </summary>
    /// <param name="sent">What the API answered.</param>
    internal static string Text(DigestSendResponse sent)
    {
        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"sent: {sent.SentCount}{Environment.NewLine}failed: {sent.FailedCount}"
        );
    }
}
