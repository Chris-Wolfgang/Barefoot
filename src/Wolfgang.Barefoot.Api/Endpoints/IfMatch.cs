using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// Reads the version a change names out of its <c>If-Match</c> (ADR 0012 §3), for a service that takes
/// the version and compares it with the row itself.
/// </summary>
internal static class IfMatch
{
    /// <summary>
    /// The version <paramref name="ifMatch"/> names.
    /// </summary>
    /// <param name="ifMatch">The <c>If-Match</c> the caller sent, or <see langword="null"/> for none.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/>: no <c>If-Match</c>, or <c>*</c>;
    /// <see cref="PreconditionErrors.Failed"/>: a value that is not one of this application's tags.
    /// </exception>
    public static long VersionOf(string? ifMatch)
    {
        // A tag that reads is checked against itself, so the rules of Precondition alone decide what
        // is refused: nothing or * (428), or a value that is not a tag (412). Whether it read is
        // asked again there, so the answer here is not needed.
        _ = EntityTag.TryParse(ifMatch, out var version);
        Precondition.Require(ifMatch, version);

        return version;
    }
}
