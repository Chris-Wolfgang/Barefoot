using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.Maintenance;

/// <summary>
/// What <c>bf-maint</c> checks in its configuration before it runs a verb (docs/SETTINGS.md, "Unknown keys
/// warn at start-up"). Of the <c>Database</c> section it reads only the two free-allowance settings: the
/// connection options are fixed in <see cref="SqlServerDatabase"/>, so any other key there is ignored, and
/// is reported so that a setting cannot hide there.
/// </summary>
internal static class MaintenanceConfiguration
{
    /// <summary>The configuration section the tool reads its settings from.</summary>
    public const string SectionName = "Database";



    /// <summary>The keys of <see cref="SectionName"/> that the tool reads.</summary>
    internal static readonly IReadOnlyList<string> KnownKeys =
    [
        "FreeQuotaErrorNumbers",
        "FreeQuotaMessagePattern",
    ];



    /// <summary>
    /// Logs one warning for each key of <see cref="SectionName"/> that the tool does not read.
    /// </summary>
    /// <param name="configuration">The tool's configuration.</param>
    /// <param name="log">Where the warnings go.</param>
    public static void WarnUnknownKeys(IConfiguration configuration, ILogger log)
    {
        foreach (var key in UnknownKeys(configuration))
        {
            log.LogWarning("Configuration key {Key} is not known to bf-maint, so it is ignored. Check its spelling and its section.", key);
        }
    }



    /// <summary>
    /// The full path of every key of <see cref="SectionName"/> that the tool does not read, in the
    /// configuration's order. A key matches whatever its case, as the configuration does.
    /// </summary>
    /// <param name="configuration">The tool's configuration.</param>
    internal static IReadOnlyList<string> UnknownKeys(IConfiguration configuration)
    {
        return configuration
            .GetSection(SectionName)
            .GetChildren()
            .Where(child => !KnownKeys.Contains(child.Key, StringComparer.OrdinalIgnoreCase))
            .Select(child => child.Path)
            .ToList();
    }
}
