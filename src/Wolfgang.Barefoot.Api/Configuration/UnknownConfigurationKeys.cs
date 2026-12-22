using System.Reflection;
using Wolfgang.Barefoot.Api.CrossOrigin;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Api.Digests;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Api.Platform;

namespace Wolfgang.Barefoot.Api.Configuration;

/// <summary>
/// Reports the keys under the API's own configuration sections that no option reads (docs/SETTINGS.md,
/// "Unknown keys warn at start-up"; ADR 0011 §6). A key typed into <c>appsettings</c> by mistake is
/// otherwise ignored without a word, so a setting could hide there.
/// </summary>
internal static class UnknownConfigurationKeys
{
    /// <summary>Each section the API binds, with the options it is bound to.</summary>
    internal static readonly IReadOnlyList<(string Section, Type Options)> Sections =
    [
        (DigestOptions.SectionName, typeof(DigestOptions)),
        (DatabaseOptions.SectionName, typeof(DatabaseOptions)),
        (MailOptions.SectionName, typeof(MailOptions)),
        (SmtpOptions.SectionName, typeof(SmtpOptions)),
        (CrossOriginOptions.SectionName, typeof(CrossOriginOptions)),
        (DatabaseStatusOptions.SectionName, typeof(DatabaseStatusOptions)),
    ];



    /// <summary>
    /// Logs one warning for each key of <see cref="Sections"/> that no option reads.
    /// </summary>
    /// <param name="configuration">The API's configuration.</param>
    /// <param name="log">Where the warnings go.</param>
    public static void Warn(IConfiguration configuration, ILogger log)
    {
        ArgumentNullException.ThrowIfNull(log);

        foreach (var key in Find(configuration))
        {
            log.LogWarning("Configuration key {Key} is not known, so it is ignored. Check its spelling and its section.", key);
        }
    }



    /// <summary>
    /// The full path of every key of <see cref="Sections"/> that no option reads, in section order and
    /// then in the configuration's order. A key matches an option whatever its case, as the binder does.
    /// </summary>
    /// <param name="configuration">The API's configuration.</param>
    internal static IReadOnlyList<string> Find(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return Sections
            .SelectMany(section => UnknownIn(configuration.GetSection(section.Section), section.Options))
            .ToList();
    }



    private static IEnumerable<string> UnknownIn(IConfigurationSection section, Type options)
    {
        var known = options
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.SetMethod is { IsPublic: true })
            .Select(property => property.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return section
            .GetChildren()
            .Where(child => !known.Contains(child.Key))
            .Select(child => child.Path);
    }
}
