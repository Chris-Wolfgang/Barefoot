using System.Linq.Expressions;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Data.Paging;

/// <summary>
/// Fetches the rows of one page by keyset (ADR 0012 §5): from the cursor onwards, in the
/// direction the cursor points, without skipping over the rows before it.
/// </summary>
internal static class Keyset
{
    /// <summary>
    /// The rows from the cursor onwards in the direction to fetch: the order of the list, or its
    /// reverse for a page that lies before the cursor. For a list ordered by a text field that is
    /// unique, so that it needs no second column to break ties.
    /// </summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <param name="rows">The rows of the whole list.</param>
    /// <param name="query">Which page.</param>
    /// <param name="field">The unique text field the list is ordered by.</param>
    public static IQueryable<T> FromCursor<T>
    (
        IQueryable<T> rows,
        PageQuery query,
        Expression<Func<T, string>> field
    )
    {
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);

        if (cursor is not null)
        {
            // The value is taken from a captured variable, not written into the tree as a constant,
            // so that the database gets it as a parameter.
            Expression<Func<string>> boundary = () => cursor.SortValue;
            var value = boundary.Body;
            var compared = Expression.Call(typeof(string), nameof(string.Compare), typeArguments: null, field.Body, value);
            var zero = Expression.Constant(0);
            var beyond = ascending
                ? Expression.GreaterThan(compared, zero)
                : Expression.LessThan(compared, zero);

            rows = rows.Where(Expression.Lambda<Func<T, bool>>(beyond, field.Parameters));
        }

        return ascending
            ? rows.OrderBy(field)
            : rows.OrderByDescending(field);
    }
}
