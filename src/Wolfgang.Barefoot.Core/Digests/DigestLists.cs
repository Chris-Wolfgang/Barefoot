using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// How the lists of digests can be ordered (DESIGN §9; ADR 0006 §5; ADR 0012 §5): by when each
/// digest was stored, newest first unless the caller asks otherwise. The id of the delivery breaks
/// ties between digests stored at the same instant.
/// </summary>
public static class DigestLists
{
    /// <summary>The created field: when a digest was stored.</summary>
    public const string Created = "created";



    /// <summary>The fields the lists of digests can be ordered by.</summary>
    public static IReadOnlyList<string> Fields { get; } = [Created];



    /// <summary>The order of a list when the caller names none: the newest digest first.</summary>
    public static PageSort NewestFirst { get; } = new(Created, IsDescending: true);



    /// <summary>
    /// When a digest was stored, as the invariant text a cursor carries.
    /// </summary>
    /// <param name="createdUtc">When the digest was stored.</param>
    public static string SortValueOf(DateTimeOffset createdUtc)
    {
        return createdUtc
            .ToUniversalTime()
            .ToString("O", CultureInfo.InvariantCulture);
    }



    /// <summary>
    /// Reads the instant a cursor carries.
    /// </summary>
    /// <param name="sortValue">The text the cursor carries.</param>
    /// <param name="createdUtc">The instant, in UTC.</param>
    /// <returns>
    /// <see langword="false"/> when the text is not an instant written by <see cref="SortValueOf"/>:
    /// the cursor is malformed.
    /// </returns>
    public static bool TryReadSortValue(string sortValue, out DateTimeOffset createdUtc)
    {
        return DateTimeOffset.TryParseExact
        (
            sortValue,
            "O",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal,
            out createdUtc
        );
    }



    /// <summary>
    /// Whether a page asked for is valid for a list of digests: its sort is one the lists know, and
    /// a cursor, when there is one, carries an instant.
    /// </summary>
    /// <param name="request">What the caller sent.</param>
    /// <param name="query">The request, read.</param>
    /// <returns><see langword="false"/> for a malformed request.</returns>
    public static bool TryResolve(PageRequest request, [NotNullWhen(true)] out PageQuery? query)
    {
        return TryResolve(request, PageFilter.None, out query);
    }



    /// <summary>
    /// Whether a page asked for is valid for a list of digests narrowed by filters: its sort is one
    /// the lists know, and a cursor, when there is one, carries an instant and was issued under the
    /// same filters.
    /// </summary>
    /// <param name="request">What the caller sent.</param>
    /// <param name="filter">The fingerprint of the filters of the list (<see cref="PageFilter.Of"/>).</param>
    /// <param name="query">The request, read.</param>
    /// <returns><see langword="false"/> for a malformed request.</returns>
    public static bool TryResolve(PageRequest request, string filter, [NotNullWhen(true)] out PageQuery? query)
    {
        if (!PageQuery.TryResolve(request, Fields, NewestFirst, filter, out var resolved)
            || (resolved.Cursor is { } cursor && !TryReadSortValue(cursor.SortValue, out _)))
        {
            query = null;
            return false;
        }

        query = resolved;

        return true;
    }
}
