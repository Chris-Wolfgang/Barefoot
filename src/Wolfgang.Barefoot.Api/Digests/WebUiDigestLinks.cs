using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Api.Digests;

/// <summary>
/// The links a digest carries into the web UI (DESIGN §9): each lands on the Results screen of the
/// search, with the run, and for a resort's link the resort, already chosen. They start with
/// <see cref="DigestOptions.WebUiBaseUrl"/>.
/// </summary>
internal sealed class WebUiDigestLinks : IDigestLinks
{
    private readonly IOptions<DigestOptions> _options;



    /// <summary>
    /// Makes the links.
    /// </summary>
    /// <param name="options">Where the web UI lives.</param>
    public WebUiDigestLinks(IOptions<DigestOptions> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        _options = options;
    }



    /// <inheritdoc />
    public Uri ForSearch(Guid runId, Guid searchId)
    {
        return new Uri($"{BaseUrl()}/searches/{searchId:D}/results?run={runId:D}");
    }



    /// <inheritdoc />
    public Uri ForResort(Guid runId, Guid searchId, Guid resortId)
    {
        return new Uri($"{BaseUrl()}/searches/{searchId:D}/results?run={runId:D}&resort={resortId:D}");
    }



    /// <summary>
    /// The web UI's address without a closing slash, so every link joins it the same way.
    /// </summary>
    /// <exception cref="InvalidOperationException">The configuration names no web UI address.</exception>
    private string BaseUrl()
    {
        var address = _options.Value.WebUiBaseUrl
            ?? throw new InvalidOperationException($"{DigestOptions.WebUiBaseUrlKey} is not set, so a digest cannot link to the web UI.");

        return address.AbsoluteUri.TrimEnd('/');
    }
}
