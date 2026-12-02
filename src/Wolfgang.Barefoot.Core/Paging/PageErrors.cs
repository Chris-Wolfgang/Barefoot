using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// The error codes of paged lists (ADR 0012 §5).
/// </summary>
public static class PageErrors
{
    /// <summary>
    /// The request for a page is malformed: a cursor this API did not issue, or issued under
    /// another sort, a field the list cannot be ordered by, or a size below one.
    /// </summary>
    public static readonly ErrorCode Malformed =
        new("page.malformed", 400, "The page that was asked for is not valid. Check the cursor, the sort and the size.");
}
