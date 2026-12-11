using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// The error codes of the Open issues (ADR 0008 §7).
/// </summary>
public static class IssueErrors
{
    /// <summary>
    /// An issue was named that is not one of the caller's unresolved issues: it does not exist, is
    /// someone else's, is resolved, or is Admin-only and the caller is not an Admin. The cases are not
    /// told apart. Its argument is the issue's id.
    /// </summary>
    public static readonly ErrorCode NotFound =
        new("issue.not_found", 404, "There is no open issue {0}.");
}
