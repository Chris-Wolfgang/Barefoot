using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// Digest links for tests: addresses under <c>https://app.example.com</c> that name the run, the
/// search and the resort, so a test can tell which link it got. They are not the web UI's routes.
/// </summary>
public sealed class TestDigestLinks : IDigestLinks
{
    /// <inheritdoc />
    public Uri ForSearch(Guid runId, Guid searchId)
    {
        return new Uri($"https://app.example.com/runs/{runId:D}/searches/{searchId:D}");
    }



    /// <inheritdoc />
    public Uri ForResort(Guid runId, Guid searchId, Guid resortId)
    {
        return new Uri($"https://app.example.com/runs/{runId:D}/searches/{searchId:D}/resorts/{resortId:D}");
    }
}
