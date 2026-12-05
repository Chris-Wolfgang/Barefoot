using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Concurrency;

/// <summary>
/// Decides whether a change may go ahead, from the <c>If-Match</c> the caller sent and the version
/// the row has now (ADR 0012 §3).
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>No <c>If-Match</c>, or <c>*</c>: <c>428</c>. A caller must say what they read.</description></item>
/// <item><description>A tag that is not the row's version, or not a tag of this application at all: <c>412</c>.</description></item>
/// <item><description>The row's version: the change may go ahead.</description></item>
/// </list>
/// A store that finds the row changed between this check and its save answers the same <c>412</c>.
/// </remarks>
public static class Precondition
{
    private const string Any = "*";



    /// <summary>
    /// What stops the change, or <see langword="null"/> when nothing does.
    /// </summary>
    /// <param name="ifMatch">The <c>If-Match</c> the caller sent, or <see langword="null"/> for none.</param>
    /// <param name="currentVersion">The version the row has now; zero for a row never saved.</param>
    public static ErrorCode? Check(string? ifMatch, long currentVersion)
    {
        if (string.IsNullOrWhiteSpace(ifMatch) || string.Equals(ifMatch.Trim(), Any, StringComparison.Ordinal))
        {
            return PreconditionErrors.Required;
        }

        return EntityTag.TryParse(ifMatch, out var version) && version == currentVersion
            ? null
            : PreconditionErrors.Failed;
    }



    /// <summary>
    /// Lets the change go ahead, or refuses it.
    /// </summary>
    /// <param name="ifMatch">The <c>If-Match</c> the caller sent, or <see langword="null"/> for none.</param>
    /// <param name="currentVersion">The version the row has now; zero for a row never saved.</param>
    /// <exception cref="ErrorCodeException">
    /// <see cref="PreconditionErrors.Required"/> or <see cref="PreconditionErrors.Failed"/>.
    /// </exception>
    public static void Require(string? ifMatch, long currentVersion)
    {
        if (Check(ifMatch, currentVersion) is { } refusal)
        {
            throw new ErrorCodeException(refusal);
        }
    }
}
