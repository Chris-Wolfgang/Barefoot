using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// Makes one page of a list from the rows a store fetched for it (ADR 0012 §5): the rows of the
/// page, the cursors of its neighbours, its position and the total.
/// </summary>
/// <remarks>
/// A store fetches one row more than the page holds, from the cursor onwards in the direction the
/// cursor points. The extra row is not shown: it says that the list goes on.
/// <para>
/// An <c>after</c> cursor carries the position of the first row of the page it opens. A
/// <c>before</c> cursor carries the position of the row it continues from (its anchor): the page it
/// opens ends just before that row, so the page starts that many rows back as it returns, whatever
/// the size of the page that issued the cursor.
/// </para>
/// </remarks>
public static class PageSlice
{
    /// <summary>
    /// The page.
    /// </summary>
    /// <typeparam name="T">The record each row is returned as.</typeparam>
    /// <param name="query">The request the rows were fetched for.</param>
    /// <param name="fetched">
    /// Up to one row more than <see cref="PageQuery.Size"/>, in the order fetched: the order of
    /// the list for a first page or an <c>after</c> cursor, the reverse for a <c>before</c> cursor.
    /// </param>
    /// <param name="countedTotal">
    /// The number of rows in the whole list, counted for a first page. It is not read when the
    /// request has a cursor, which carries the total.
    /// </param>
    /// <param name="keyOf">The value of the sort field of a row, as invariant text, and the row's id.</param>
    public static Page<T> Of<T>
    (
        PageQuery query,
        IReadOnlyList<T> fetched,
        int countedTotal,
        Func<T, (string SortValue, Guid RowId)> keyOf
    )
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(fetched);
        ArgumentNullException.ThrowIfNull(keyOf);

        var cursor = query.Cursor;
        var isBefore = cursor?.IsBefore == true;
        var goesOn = fetched.Count > query.Size;
        var items = fetched
            .Take(query.Size)
            .ToList();

        if (isBefore)
        {
            items.Reverse();
        }

        var total = cursor?.TotalCount ?? countedTotal;
        var firstIndex = FirstIndexOf(cursor, goesOn, items.Count);

        if (items.Count == 0)
        {
            return new Page<T>(items, NextCursor: null, PreviousCursor: null, firstIndex, total);
        }

        var hasNext = isBefore || goesOn;
        var hasPrevious = isBefore ? goesOn : cursor is not null;

        return new Page<T>
        (
            items,
            hasNext ? Neighbour(query, keyOf(items[^1]), isBefore: false, After(firstIndex, items.Count), total) : null,
            hasPrevious ? Neighbour(query, keyOf(items[0]), isBefore: true, firstIndex, total) : null,
            firstIndex,
            total
        );
    }



    /// <summary>
    /// The position in the whole list of the first row of the page. A <c>before</c> page that does
    /// not go on starts the list; one that does starts as many rows before the anchor as it returns.
    /// </summary>
    private static int FirstIndexOf(PageCursor? cursor, bool goesOn, int returnedCount)
    {
        if (cursor is not { IsBefore: true })
        {
            return cursor?.FirstItemIndex ?? 0;
        }

        return goesOn
            ? (int)Math.Max(0, (long)cursor.FirstItemIndex - returnedCount)
            : 0;
    }



    /// <summary>
    /// The position after some rows. A cursor is text a caller can edit, so the position it carries
    /// may be any number; the sum stops at the largest position there is and never wraps.
    /// </summary>
    private static int After(int firstIndex, int count)
    {
        return (int)Math.Min((long)firstIndex + count, int.MaxValue);
    }



    /// <summary>
    /// The cursor of the page next to this one, on the side of the row given.
    /// </summary>
    private static string Neighbour
    (
        PageQuery query,
        (string SortValue, Guid RowId) key,
        bool isBefore,
        int firstItemIndex,
        int total
    )
    {
        var cursor = new PageCursor
        {
            Sort = query.Sort.Text,
            IsBefore = isBefore,
            SortValue = key.SortValue,
            RowId = key.RowId,
            FirstItemIndex = firstItemIndex,
            TotalCount = total,
            Filter = query.Filter,
        };

        return cursor.Encode();
    }
}
