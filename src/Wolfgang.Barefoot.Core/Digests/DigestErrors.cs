using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The error codes of the stored digests.
/// </summary>
public static class DigestErrors
{
    /// <summary>
    /// A digest was named that does not exist, or that the caller may not see; the two are not told
    /// apart. Its argument is the delivery.
    /// </summary>
    public static readonly ErrorCode NotFound =
        new("digest.not_found", 404, "There is no digest {0}.");
}
