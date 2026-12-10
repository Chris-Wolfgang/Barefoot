using System.Globalization;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// One page of a list that is worked out in memory, by keyset (ADR 0012 §5): the rows from the
/// cursor onwards in the direction the cursor points, as a store's query would fetch them, made
/// into a page by <see cref="PageSlice"/>. It serves lists whose rows are computed, not read.
/// </summary>
/// <remarks>
/// A row's sort value is compared as text, ordinally, and the row id breaks ties. The texts of
/// <see cref="Amount"/>, <see cref="Date"/> and <see cref="Instant"/> sort as their values do.
/// </remarks>
public static class KeysetSlice
{
    /// <summary>
    /// The page.
    /// </summary>
    /// <typeparam name="T">The record each row is returned as.</typeparam>
    /// <param name="rows">Every row of the list, in any order.</param>
    /// <param name="query">Which page.</param>
    /// <param name="keyOf">The value of the sort field of a row, as text, and the row's id.</param>
    public static Page<T> Of<T>
    (
        IReadOnlyCollection<T> rows,
        PageQuery query,
        Func<T, (string SortValue, Guid RowId)> keyOf
    )
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(keyOf);

        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var keyed = rows.Select(row => (Row: row, Key: keyOf(row)));

        if (cursor is not null)
        {
            keyed = keyed.Where
            (
                item => ascending
                    ? Compare(item.Key, cursor) > 0
                    : Compare(item.Key, cursor) < 0
            );
        }

        var ordered = ascending
            ? keyed
                .OrderBy(item => item.Key.SortValue, StringComparer.Ordinal)
                .ThenBy(item => item.Key.RowId)
            : keyed
                .OrderByDescending(item => item.Key.SortValue, StringComparer.Ordinal)
                .ThenByDescending(item => item.Key.RowId);

        var fetched = ordered
            .Take(query.Size + 1)
            .Select(item => item.Row)
            .ToList();

        return PageSlice.Of(query, fetched, rows.Count, keyOf);
    }



    /// <summary>
    /// An amount as a sort value: zero-padded to a fixed width, so that amounts that are not
    /// negative sort as text as they do as numbers.
    /// </summary>
    /// <param name="amount">The amount, not negative.</param>
    public static string Amount(decimal amount)
    {
        return amount.ToString("0000000000000000.0000", CultureInfo.InvariantCulture);
    }



    /// <summary>
    /// A date as a sort value: <c>yyyy-MM-dd</c>.
    /// </summary>
    /// <param name="date">The date.</param>
    public static string Date(DateOnly date)
    {
        return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }



    /// <summary>
    /// An instant as a sort value: its UTC time to the tick.
    /// </summary>
    /// <param name="instant">The instant.</param>
    public static string Instant(DateTimeOffset instant)
    {
        return instant.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
    }



    private static int Compare((string SortValue, Guid RowId) key, PageCursor cursor)
    {
        var byValue = string.CompareOrdinal(key.SortValue, cursor.SortValue);

        return byValue != 0
            ? byValue
            : key.RowId.CompareTo(cursor.RowId);
    }
}
