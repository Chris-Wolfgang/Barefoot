namespace Wolfgang.Barefoot.Api.Digests;

/// <summary>
/// What the API's digests need from the installation: where the web UI lives, for their links, and
/// the product's name (DESIGN §9, §12; ADR 0009). Bootstrap configuration under
/// <see cref="SectionName"/> (docs/SETTINGS.md).
/// </summary>
internal sealed class DigestOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Barefoot";

    /// <summary>The configuration key of <see cref="WebUiBaseUrl"/>.</summary>
    public const string WebUiBaseUrlKey = SectionName + ":" + nameof(WebUiBaseUrl);

    /// <summary>The configuration key of <see cref="ProductName"/>.</summary>
    public const string ProductNameKey = SectionName + ":" + nameof(ProductName);

    /// <summary>The product name until one is chosen (ADR 0009).</summary>
    public const string DefaultProductName = "Barefoot Vacation";



    /// <summary>
    /// The address the web UI is served at, which every digest link starts with;
    /// <see langword="null"/> when the configuration has none.
    /// </summary>
    public Uri? WebUiBaseUrl { get; set; }



    /// <summary>The product's display name, shown in a digest's header, links and footer.</summary>
    public string ProductName { get; set; } = DefaultProductName;
}
