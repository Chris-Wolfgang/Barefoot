using System.CommandLine;
using System.Globalization;
using System.Reflection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// The verb <c>bf-scraper version</c>: the build of this tool and the API contract it was built for. It is the
/// one verb that does not call the API, so it answers when the API is out of step (ADR 0007).
/// </summary>
internal static class VersionCommand
{
    /// <summary>
    /// Makes the verb.
    /// </summary>
    public static Command Create()
    {
        var command = new Command("version", "Shows the build of this tool and the API contract it was built for. Calls nothing.");

        command.SetAction
        (
            async (parsed, _) =>
            {
                await parsed
                    .InvocationConfiguration
                    .Output
                    .WriteLineAsync(Text(typeof(VersionCommand).Assembly))
                    .ConfigureAwait(false);

                return (int)ExitCode.Ok;
            }
        );

        return command;
    }



    /// <summary>
    /// What the verb writes: <c>bf-scraper</c> and the build on one line, the contract and its revision on
    /// the next.
    /// </summary>
    /// <param name="assembly">The assembly whose build is shown.</param>
    internal static string Text(Assembly assembly)
    {
        var build = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion
            ?? assembly.GetName().Version!.ToString();

        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"bf-scraper {build}{Environment.NewLine}contract {ContractVersion.Name} revision {ContractVersion.Revision}"
        );
    }
}
