using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Issues;

/// <summary>
/// The error codes of the Open issues (ADR 0008 §7).
/// </summary>
public static class IssueErrors
{
    /// <summary>The most characters the note of a resolve by hand may have.</summary>
    public const int MaxNoteLength = 500;



    /// <summary>
    /// An issue was named that is not one of the caller's unresolved issues: it does not exist, is
    /// someone else's, is resolved, or is Admin-only and the caller is not an Admin. The cases are not
    /// told apart. Its argument is the issue's id.
    /// </summary>
    public static readonly ErrorCode NotFound =
        new("issue.not_found", 404, "There is no open issue {0}.");

    /// <summary>
    /// An Admin tried to resolve by hand an issue of a kind that resolves itself when what it is about
    /// is put right (<see cref="IssueKinds.ResolvableByHand"/>). Its arguments are the issue's id and
    /// what will resolve it.
    /// </summary>
    public static readonly ErrorCode ResolvesItself =
        new("issue.resolves_itself", 409, "Issue {0} clears on its own, so it cannot be resolved by hand. {1}", ErrorSeverity.Warning);

    /// <summary>
    /// The note given with a resolve by hand is longer than is stored. Its argument is the most
    /// characters.
    /// </summary>
    public static readonly ErrorCode NoteTooLong =
        new("issue.note_too_long", 422, "A note is at most {0} characters.", ErrorSeverity.Warning);
}
