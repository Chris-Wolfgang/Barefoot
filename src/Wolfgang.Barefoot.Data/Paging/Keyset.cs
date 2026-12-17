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



    /// <summary>
    /// The rows from the cursor onwards in the direction to fetch, as <see cref="FromCursor{T}(IQueryable{T}, PageQuery, Expression{Func{T, string}})"/>
    /// gives them, for a list ordered by a text field that two rows may share: the row id breaks
    /// the tie, in the same direction.
    /// </summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <param name="rows">The rows of the whole list.</param>
    /// <param name="query">Which page.</param>
    /// <param name="field">The text field the list is ordered by.</param>
    /// <param name="id">The row's id.</param>
    public static IQueryable<T> FromCursor<T>
    (
        IQueryable<T> rows,
        PageQuery query,
        Expression<Func<T, string>> field,
        Expression<Func<T, Guid>> id
    )
    {
        return ThenById
        (
            rows,
            query,
            field,
            id,
            (cursor, ascending) =>
            {
                // The value is taken from a captured variable, not written into the tree as a
                // constant, so that the database gets it as a parameter.
                Expression<Func<string>> boundary = () => cursor.SortValue;
                var compared = Expression.Call(typeof(string), nameof(string.Compare), typeArguments: null, field.Body, boundary.Body);
                var zero = Expression.Constant(0);
                var beyond = ascending
                    ? Expression.GreaterThan(compared, zero)
                    : Expression.LessThan(compared, zero);

                return (beyond, Expression.Equal(compared, zero));
            }
        );
    }



    /// <summary>
    /// The rows from the cursor onwards in the direction to fetch, for a list ordered by an instant
    /// that two rows may share: the row id breaks the tie, in the same direction.
    /// </summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <param name="rows">The rows of the whole list.</param>
    /// <param name="query">Which page.</param>
    /// <param name="field">The instant the list is ordered by.</param>
    /// <param name="id">The row's id.</param>
    /// <param name="instantOf">Reads the instant a cursor's sort value holds.</param>
    public static IQueryable<T> FromCursor<T>
    (
        IQueryable<T> rows,
        PageQuery query,
        Expression<Func<T, DateTimeOffset>> field,
        Expression<Func<T, Guid>> id,
        Func<string, DateTimeOffset> instantOf
    )
    {
        return ThenById
        (
            rows,
            query,
            field,
            id,
            (cursor, ascending) =>
            {
                // The value is taken from a captured variable, not written into the tree as a
                // constant, so that the database gets it as a parameter.
                var instant = instantOf(cursor.SortValue);
                Expression<Func<DateTimeOffset>> boundary = () => instant;
                var beyond = ascending
                    ? Expression.GreaterThan(field.Body, boundary.Body)
                    : Expression.LessThan(field.Body, boundary.Body);

                return (beyond, Expression.Equal(field.Body, boundary.Body));
            }
        );
    }



    /// <summary>
    /// The rows from the cursor onwards, ordered by a field and then by the row id, both in the
    /// direction to fetch.
    /// </summary>
    /// <typeparam name="T">The row.</typeparam>
    /// <typeparam name="TField">The type of the field.</typeparam>
    /// <param name="rows">The rows of the whole list.</param>
    /// <param name="query">Which page.</param>
    /// <param name="field">The field the list is ordered by.</param>
    /// <param name="id">The row's id.</param>
    /// <param name="compare">
    /// For a cursor and the direction to fetch: whether a row's field lies beyond the cursor's, and
    /// whether it equals it. Both are written over the parameter of <paramref name="field"/>.
    /// </param>
    private static IQueryable<T> ThenById<T, TField>
    (
        IQueryable<T> rows,
        PageQuery query,
        Expression<Func<T, TField>> field,
        Expression<Func<T, Guid>> id,
        Func<PageCursor, bool, (Expression Beyond, Expression Same)> compare
    )
    {
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var row = field.Parameters[0];
        var rowId = new ParameterSwap(id.Parameters[0], row).Visit(id.Body);

        if (cursor is not null)
        {
            // The id is taken from a captured variable for the same reason as the field's value.
            Expression<Func<Guid>> boundaryId = () => cursor.RowId;
            var (beyond, same) = compare(cursor, ascending);
            var idBeyond = ascending
                ? Expression.GreaterThan(rowId, boundaryId.Body)
                : Expression.LessThan(rowId, boundaryId.Body);
            var after = Expression.OrElse(beyond, Expression.AndAlso(same, idBeyond));

            rows = rows.Where(Expression.Lambda<Func<T, bool>>(after, row));
        }

        var byId = Expression.Lambda<Func<T, Guid>>(rowId, row);

        return ascending
            ? rows
                .OrderBy(field)
                .ThenBy(byId)
            : rows
                .OrderByDescending(field)
                .ThenByDescending(byId);
    }



    /// <summary>
    /// Puts one parameter of an expression in the place of another, so that two lambdas over the
    /// same row can be joined into one.
    /// </summary>
    private sealed class ParameterSwap(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node)
        {
            // Stryker disable once Conditional : the only body visited is an id selector such as row => row.Id, whose one parameter is from, so always taking to changes nothing a test can see.
            return node == from ? to : node;
        }
    }
}
