namespace Wolfgang.Barefoot.Api.CrossOrigin;

/// <summary>
/// Which web origins may call the API from a browser (DESIGN §10; ADR 0011 §6): bootstrap
/// configuration under <see cref="SectionName"/> (docs/SETTINGS.md), applied at start-up whether or
/// not the database is awake. Empty by default: the browser never calls the API, the web host does.
/// </summary>
internal sealed class CrossOriginOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Cors";

    /// <summary>The configuration key of <see cref="AllowedOrigins"/>.</summary>
    public const string AllowedOriginsKey = SectionName + ":" + nameof(AllowedOrigins);



    /// <summary>
    /// The origins allowed, each a scheme, a host and an optional port, for example
    /// <c>https://web.example</c>; empty when no browser may call the API.
    /// </summary>
    public IReadOnlyList<string> AllowedOrigins { get; set; } = [];
}
