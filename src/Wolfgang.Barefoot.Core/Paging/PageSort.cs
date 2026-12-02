using System.Diagnostics.CodeAnalysis;

namespace Wolfgang.Barefoot.Core.Paging;

/// <summary>
/// The order of a list (ADR 0012 §5): one field, ascending or descending. A caller writes it as the
/// field's name, with a leading <c>-</c> for descending.
/// </summary>
/// <param name="Field">The field the list is ordered by, as the list names it.</param>
/// <param name="IsDescending">Whether the order is from the largest value to the smallest.</param>
public sealed record PageSort(string Field, bool IsDescending)
{
    /// <summary>
    /// The sort as a caller writes it: the field's name, with a leading <c>-</c> for descending.
    /// A cursor is bound to this text.
    /// </summary>
    public string Text => IsDescending ? "-" + Field : Field;



    /// <summary>
    /// Reads the sort a caller asked for.
    /// </summary>
    /// <param name="text">What the caller sent, or <see langword="null"/> for nothing.</param>
    /// <param name="fields">The fields the list can be ordered by, as the list names them.</param>
    /// <param name="fallback">The order of the list when the caller names none.</param>
    /// <param name="sort">
    /// The sort, with the field spelled as the list names it; <paramref name="fallback"/> when the
    /// caller sent nothing.
    /// </param>
    /// <returns><see langword="false"/> when the field is not one the list can be ordered by.</returns>
    public static bool TryParse
    (
        string? text,
        IEnumerable<string> fields,
        PageSort fallback,
        [NotNullWhen(true)] out PageSort? sort
    )
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(fallback);

        if (string.IsNullOrWhiteSpace(text))
        {
            sort = fallback;
            return true;
        }

        var trimmed = text.Trim();
        var isDescending = trimmed.StartsWith('-');
        var name = isDescending ? trimmed[1..] : trimmed;
        var field = fields.FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase));

        sort = field is null
            ? null
            : new PageSort(field, isDescending);

        return sort is not null;
    }
}
