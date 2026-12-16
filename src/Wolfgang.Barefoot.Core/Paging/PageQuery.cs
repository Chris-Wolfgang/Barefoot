using System.Diagnostics.CodeAnalysis;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// A request for one page of a list, read and checked (ADR 0012 §5): the order, the size, and the
/// cursor the page continues from when it is not the first.
/// </summary>
/// <param name="Sort">The order of the list.</param>
/// <param name="Size">How many rows the page holds at most.</param>
/// <param name="Cursor">Where the page starts, or <see langword="null"/> for the first page.</param>
public sealed record PageQuery(PageSort Sort, int Size, PageCursor? Cursor)
{
    /// <summary>
    /// The fingerprint of the filters of the list (<see cref="PageFilter"/>), which the cursors of
    /// its pages carry. <see cref="PageFilter.None"/> for a list that nothing narrows.
    /// </summary>
    public string Filter { get; init; } = PageFilter.None;



    /// <summary>
    /// Reads what a caller asked for.
    /// </summary>
    /// <param name="request">What the caller sent.</param>
    /// <param name="fields">The fields the list can be ordered by, as the list names them.</param>
    /// <param name="fallback">The order of the list when the caller names none.</param>
    /// <param name="query">The request, read.</param>
    /// <returns>
    /// <see langword="false"/> for a malformed request: a size below one, a field the list cannot
    /// be ordered by, both an <c>after</c> and a <c>before</c> cursor, text that is not a cursor, a
    /// cursor sent in the wrong one of the two, or a cursor issued under another sort or under
    /// filters (it is read as a list that nothing narrows).
    /// </returns>
    public static bool TryResolve
    (
        PageRequest request,
        IEnumerable<string> fields,
        PageSort fallback,
        [NotNullWhen(true)] out PageQuery? query
    )
    {
        return TryResolve(request, fields, fallback, PageFilter.None, out query);
    }



    /// <summary>
    /// Reads what a caller asked for, of a list narrowed by filters.
    /// </summary>
    /// <param name="request">What the caller sent.</param>
    /// <param name="fields">The fields the list can be ordered by, as the list names them.</param>
    /// <param name="fallback">The order of the list when the caller names none.</param>
    /// <param name="filter">The fingerprint of the filters of the list (<see cref="PageFilter.Of"/>).</param>
    /// <param name="query">The request, read.</param>
    /// <returns>
    /// <see langword="false"/> for a malformed request: a size below one, a field the list cannot
    /// be ordered by, both an <c>after</c> and a <c>before</c> cursor, text that is not a cursor, a
    /// cursor sent in the wrong one of the two, or a cursor issued under another sort or other
    /// filters.
    /// </returns>
    public static bool TryResolve
    (
        PageRequest request,
        IEnumerable<string> fields,
        PageSort fallback,
        string filter,
        [NotNullWhen(true)] out PageQuery? query
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(filter);

        query = null;

        if (!PageSize.TryResolve(request.Size, out var size)
            || !PageSort.TryParse(request.Sort, fields, fallback, out var sort)
            || !TryReadCursor(request, sort, filter, out var cursor))
        {
            return false;
        }

        query = new PageQuery(sort, size, cursor) { Filter = filter };

        return true;
    }



    /// <summary>
    /// The cursor of the request: none for a first page, otherwise the one sent as <c>after</c> or
    /// as <c>before</c>, which must point the way it was sent and belong to the sort and the filters.
    /// </summary>
    private static bool TryReadCursor(PageRequest request, PageSort sort, string filter, out PageCursor? cursor)
    {
        cursor = null;

        if (request.After is null && request.Before is null)
        {
            return true;
        }

        if (request.After is not null && request.Before is not null)
        {
            return false;
        }

        var isBefore = request.Before is not null;

        if (!PageCursor.TryDecode(request.After ?? request.Before, out var read)
            || read.IsBefore != isBefore
            || !string.Equals(read.Sort, sort.Text, StringComparison.Ordinal)
            || !string.Equals(read.Filter, filter, StringComparison.Ordinal))
        {
            return false;
        }

        cursor = read;

        return true;
    }
}
