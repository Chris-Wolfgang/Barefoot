namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// Where the web host finds the API: bootstrap configuration under <see cref="SectionName"/>
/// (docs/SETTINGS.md), the same key <c>bf</c> reads.
/// </summary>
internal sealed class ApiOptions
{
    /// <summary>The configuration section of the options.</summary>
    public const string SectionName = "Api";

    /// <summary>The configuration key of <see cref="BaseUrl"/>.</summary>
    public const string BaseUrlKey = SectionName + ":" + nameof(BaseUrl);



    private const char PathSeparator = '/';



    /// <summary>
    /// The API's address, such as <c>https://api.example.com/</c>: an absolute http or https address
    /// with no query and no fragment. Required.
    /// </summary>
    public Uri? BaseUrl { get; set; }



    /// <summary>
    /// <see cref="BaseUrl"/> ending in <c>/</c>, so a relative route resolves under it rather than
    /// beside its last segment.
    /// </summary>
    /// <exception cref="InvalidOperationException"><see cref="BaseUrl"/> is not set.</exception>
    public Uri BaseAddress()
    {
        var address = BaseUrl ?? throw new InvalidOperationException($"{BaseUrlKey} is not set.");

        return address.AbsoluteUri.EndsWith(PathSeparator)
            ? address
            : new Uri(address.AbsoluteUri + PathSeparator);
    }
}
