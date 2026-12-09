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
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var row = field.Parameters[0];
        var rowId = new ParameterSwap(id.Parameters[0], row).Visit(id.Body);

        if (cursor is not null)
        {
            // The values are taken from captured variables, not written into the tree as
            // constants, so that the database gets them as parameters.
            Expression<Func<string>> boundary = () => cursor.SortValue;
            Expression<Func<Guid>> boundaryId = () => cursor.RowId;
            var compared = Expression.Call(typeof(string), nameof(string.Compare), typeArguments: null, field.Body, boundary.Body);
            var zero = Expression.Constant(0);
            var beyond = ascending
                ? Expression.OrElse
                (
                    Expression.GreaterThan(compared, zero),
                    Expression.AndAlso(Expression.Equal(compared, zero), Expression.GreaterThan(rowId, boundaryId.Body))
                )
                : Expression.OrElse
                (
                    Expression.LessThan(compared, zero),
                    Expression.AndAlso(Expression.Equal(compared, zero), Expression.LessThan(rowId, boundaryId.Body))
                );

            rows = rows.Where(Expression.Lambda<Func<T, bool>>(beyond, row));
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
            return node == from ? to : node;
        }
    }
}
