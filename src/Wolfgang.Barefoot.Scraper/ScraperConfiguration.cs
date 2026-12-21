using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// What <c>bf-scraper</c> reads from its configuration, and what it checks there before it runs a verb
/// (docs/SETTINGS.md, Bootstrap configuration). The <c>Api</c> section holds the API's address; until
/// Entra is connected (ADR 0005) the API signs every request in itself, so there is no sign-in to set.
/// </summary>
internal static class ScraperConfiguration
{
    /// <summary>The configuration section the tool reads its settings from.</summary>
    public const string SectionName = "Api";



    /// <summary>The key of the API's address, such as <c>https://api.example.com/</c>.</summary>
    public const string BaseUrlKey = SectionName + ":BaseUrl";



    /// <summary>The character the API's address ends in, so relative routes resolve under it.</summary>
    private const char PathSeparator = '/';



    /// <summary>The keys of <see cref="SectionName"/> that the tool reads.</summary>
    internal static readonly IReadOnlyList<string> KnownKeys =
    [
        "BaseUrl",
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
            log.LogWarning("Configuration key {Key} is not known to bf-scraper, so it is ignored. Check its spelling and its section.", key);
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



    /// <summary>
    /// Reads the API's address.
    /// </summary>
    /// <param name="configuration">The tool's configuration.</param>
    /// <param name="baseUrl">
    /// The address, ending in <c>/</c> so a route can be put after it; <see langword="null"/> when the
    /// key is not set, which only a verb that calls the API refuses.
    /// </param>
    /// <returns>
    /// <see langword="false"/> when the key is set but is not an absolute http or https address with
    /// no query and no fragment.
    /// </returns>
    public static bool TryReadBaseUrl(IConfiguration configuration, out Uri? baseUrl)
    {
        baseUrl = null;

        var text = configuration[BaseUrlKey];
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var address)
            || (!string.Equals(address.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
                && !string.Equals(address.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal))
            || address.Query.Length > 0
            || address.Fragment.Length > 0)
        {
            return false;
        }

        baseUrl = address.AbsoluteUri.EndsWith(PathSeparator)
            ? address
            : new Uri(address.AbsoluteUri + PathSeparator);

        return true;
    }
}
