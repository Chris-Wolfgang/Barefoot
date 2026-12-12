using System.Globalization;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// Writes the query string of a call: each value that is given, escaped, in the order named.
/// </summary>
internal static class Query
{
    /// <summary>
    /// <paramref name="path"/> with the given values appended as its query, or alone when none is given.
    /// </summary>
    /// <param name="path">The route below the version prefix.</param>
    /// <param name="values">The names and values; a <see langword="null"/> value is left out.</param>
    internal static string Of(string path, params (string Name, string? Value)[] values)
    {
        var given = values
            .Where(value => value.Value is not null)
            .Select(value => value.Name + "=" + Uri.EscapeDataString(value.Value!))
            .ToList();

        return given.Count == 0
            ? path
            : path + "?" + string.Join('&', given);
    }



    /// <summary>
    /// The four values of a page, named as every list operation names them.
    /// </summary>
    /// <param name="page">Which page.</param>
    internal static (string Name, string? Value)[] PageOf(PageRequest page)
    {
        return
        [
            ("after", page.After),
            ("before", page.Before),
            ("sort", page.Sort),
            ("size", page.Size?.ToString(CultureInfo.InvariantCulture)),
        ];
    }



    /// <summary>A date as the contract writes one: <c>yyyy-MM-dd</c>, whatever the culture.</summary>
    /// <param name="date">The date, or <see langword="null"/> to leave the value out.</param>
    internal static string? DateOf(DateOnly? date)
    {
        return date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
