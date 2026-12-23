using System.CommandLine;
using System.Globalization;
using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.Core.Settings;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// The verb <c>bf settings</c> and its four steps, <c>list</c>, <c>get</c>, <c>set</c> and
/// <c>reset</c> (ADR 0011, docs/SETTINGS.md). They call the same endpoints as the Settings page. A
/// change first reads the setting and names the version it read as <c>If-Match</c>.
/// </summary>
/// <remarks>
/// A key the registry does not have and a value the setting refuses are bad arguments and exit
/// <see cref="ExitCode.Usage"/>. A setting someone else changed between the read and the change exits
/// <see cref="ExitCode.Refused"/>, and says what its value is now.
/// </remarks>
internal static class SettingsCommand
{
    /// <summary>What a field with nothing in it is written as.</summary>
    internal const string None = "-";



    /// <summary>
    /// Makes the verb and its steps.
    /// </summary>
    /// <param name="api">How the steps reach the API.</param>
    public static Command Create(ApiConnection api)
    {
        return new Command("settings", "Reads and changes the operating settings, as the Settings page does. Needs the Admin role.")
        {
            List(api),
            Get(api),
            Set(api),
            Reset(api),
        };
    }



    /// <summary>
    /// What <c>list</c> writes for one setting: one line of tab-separated fields, the key, the value,
    /// the default, who last changed it (<see cref="None"/> when nobody has) and the description.
    /// </summary>
    /// <param name="setting">The setting.</param>
    internal static string Line(SettingResponse setting)
    {
        return string.Join
        (
            '\t',
            setting.Key,
            setting.Value,
            setting.Default,
            setting.UpdatedBy ?? None,
            setting.Description
        );
    }



    /// <summary>
    /// What <c>get</c>, <c>set</c> and <c>reset</c> write: every field of the setting, one
    /// <c>name: value</c> to a line, with <see cref="None"/> for a field with nothing in it.
    /// </summary>
    /// <param name="setting">The setting.</param>
    internal static string Text(SettingResponse setting)
    {
        var updatedUtc = setting.UpdatedUtc?.ToString("O", CultureInfo.InvariantCulture) ?? None;
        var restart = setting.RequiresRestart
            ? "true"
            : "false";

        return string.Join
        (
            Environment.NewLine,
            $"key: {setting.Key}",
            $"value: {setting.Value}",
            $"default: {setting.Default}",
            $"type: {setting.Type}",
            $"description: {setting.Description}",
            string.Create(CultureInfo.InvariantCulture, $"version: {setting.Version}"),
            $"requires-restart: {restart}",
            $"updated-by: {setting.UpdatedBy ?? None}",
            $"updated-at: {updatedUtc}"
        );
    }



    /// <summary>
    /// What a change that found the setting changed by someone else says: nothing was changed, and
    /// what the value is now.
    /// </summary>
    /// <param name="now">The setting as it is now.</param>
    internal static string ChangedMeanwhile(SettingResponse now)
    {
        return $"{now.Key} was changed by {now.UpdatedBy ?? "someone else"} while bf was changing it, so nothing was changed. Its value is now {now.Value}. Run the command again to change it.";
    }



    private static Command List(ApiConnection api)
    {
        var command = new Command("list", "Lists every setting, one to a line: key, value, default, who last changed it and the description, separated by tabs.");

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                async (client, cancellation) =>
                {
                    var settings = await client
                        .Settings
                        .ListAsync(cancellation)
                        .ConfigureAwait(false);

                    foreach (var setting in settings)
                    {
                        await parsed
                            .InvocationConfiguration
                            .Output
                            .WriteLineAsync(Line(setting))
                            .ConfigureAwait(false);
                    }

                    return (int)ExitCode.Ok;
                },
                cancellationToken
            )
        );

        return command;
    }



    private static Command Get(ApiConnection api)
    {
        var key = KeyArgument();

        var command = new Command("get", "Shows one setting: its value, default, type, description and who last changed it.")
        {
            key,
        };

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                (client, cancellation) => AnsweredAsync
                (
                    parsed.InvocationConfiguration,
                    client.Settings,
                    parsed.GetRequiredValue(key),
                    (settings, name) => settings.GetAsync(name, cancellation),
                    // Stryker disable once Boolean : get names no version, so the API never answers it with 412.
                    static _ => false,
                    cancellation
                ),
                cancellationToken
            )
        );

        return command;
    }



    private static Command Set(ApiConnection api)
    {
        var key = KeyArgument();
        var value = new Argument<string>("value")
        {
            Description = "The new value, as invariant text, such as 300 or true.",
        };

        var command = new Command("set", "Changes one setting's value. The API checks it against the setting's limits.")
        {
            key,
            value,
        };

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                (client, cancellation) => AnsweredAsync
                (
                    parsed.InvocationConfiguration,
                    client.Settings,
                    parsed.GetRequiredValue(key),
                    async (settings, name) =>
                    {
                        var read = await settings
                            .GetAsync(name, cancellation)
                            .ConfigureAwait(false);

                        return await settings
                            .SetAsync(name, read.Version, new SetSettingRequest(parsed.GetRequiredValue(value)), cancellation)
                            .ConfigureAwait(false);
                    },
                    now => string.Equals(now.Value, parsed.GetRequiredValue(value), StringComparison.Ordinal),
                    cancellation
                ),
                cancellationToken
            )
        );

        return command;
    }



    private static Command Reset(ApiConnection api)
    {
        var key = KeyArgument();

        var command = new Command("reset", "Returns one setting to its default. A setting already at its default is left as it is.")
        {
            key,
        };

        command.SetAction
        (
            (parsed, cancellationToken) => api.RunAsync
            (
                parsed.InvocationConfiguration,
                (client, cancellation) => AnsweredAsync
                (
                    parsed.InvocationConfiguration,
                    client.Settings,
                    parsed.GetRequiredValue(key),
                    async (settings, name) =>
                    {
                        var read = await settings
                            .GetAsync(name, cancellation)
                            .ConfigureAwait(false);

                        // Version 0 means no value is stored and the default applies already
                        // (ADR 0011 §5); the API answers a reset of it with 412, so none is sent.
                        if (read.Version == 0)
                        {
                            return read;
                        }

                        await settings
                            .ResetAsync(name, read.Version, cancellation)
                            .ConfigureAwait(false);

                        return read with
                        {
                            Value = read.Default,
                            Version = 0,
                            UpdatedUtc = null,
                            UpdatedBy = null,
                        };
                    },
                    static now => now.Version == 0,
                    cancellation
                ),
                cancellationToken
            )
        );

        return command;
    }



    private static Argument<string> KeyArgument()
    {
        return new Argument<string>("key")
        {
            Description = "The setting's key, such as run.lease_seconds.",
        };
    }



    /// <summary>
    /// Runs one step on one setting and writes the setting it ends with. The API's answers that are
    /// about the setting or the arguments are one line on the error stream and an exit code.
    /// </summary>
    /// <param name="streams">Where the step writes its output and its errors.</param>
    /// <param name="settings">The settings endpoints.</param>
    /// <param name="key">The setting's key.</param>
    /// <param name="step">The step, which returns the setting as it leaves it.</param>
    /// <param name="asked">
    /// Whether the setting read back after a 412 already is what the step asked for. The transport
    /// sends a change again after a lost answer, and a repeat of a change that was applied is 412
    /// (docs/API-CONVENTIONS.md), so a 412 alone does not mean someone else changed it.
    /// </param>
    /// <param name="cancellationToken">Stops the calls.</param>
    /// <returns>
    /// <see cref="ExitCode.Ok"/>, also after a 412 when the setting is now what the step asked for;
    /// <see cref="ExitCode.Usage"/> for an unknown key (404) or a refused value (422);
    /// <see cref="ExitCode.Refused"/> when someone else changed the setting meanwhile (412).
    /// </returns>
    private static async Task<int> AnsweredAsync
    (
        InvocationConfiguration streams,
        ISettingService settings,
        string key,
        Func<ISettingService, string, Task<SettingResponse>> step,
        Func<SettingResponse, bool> asked,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var setting = await step(settings, key).ConfigureAwait(false);

            await streams
                .Output
                .WriteLineAsync(Text(setting))
                .ConfigureAwait(false);

            return (int)ExitCode.Ok;
        }
        catch (ApiCallException failure) when (failure.Status is HttpStatusCode.NotFound or HttpStatusCode.UnprocessableEntity)
        {
            await streams
                .Error
                .WriteLineAsync(failure.Problem?.Detail ?? failure.Message)
                .ConfigureAwait(false);

            return (int)ExitCode.Usage;
        }
        catch (ApiCallException failure) when (failure.Status == HttpStatusCode.PreconditionFailed)
        {
            var now = await settings
                .GetAsync(key, cancellationToken)
                .ConfigureAwait(false);

            if (asked(now))
            {
                await streams
                    .Output
                    .WriteLineAsync(Text(now))
                    .ConfigureAwait(false);

                return (int)ExitCode.Ok;
            }

            await streams
                .Error
                .WriteLineAsync(ChangedMeanwhile(now))
                .ConfigureAwait(false);

            return (int)ExitCode.Refused;
        }
    }
}
