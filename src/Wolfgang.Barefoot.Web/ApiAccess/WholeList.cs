using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// Reads every page of a list that is short enough to hold, such as the resorts a picker offers.
/// </summary>
internal static class WholeList
{
    /// <summary>
    /// Reads the list from its first page to its last, in pages as long as the API allows.
    /// </summary>
    /// <typeparam name="T">The record of a row.</typeparam>
    /// <param name="read">Reads one page.</param>
    /// <returns>Every row, in the list's order.</returns>
    public static async Task<IReadOnlyList<T>> ReadAsync<T>(Func<PageRequest, Task<Page<T>>> read)
    {
        var rows = new List<T>();
        string? after = null;

        do
        {
            var page = await read(new PageRequest(After: after, Size: PageSize.Max)).ConfigureAwait(false);
            rows.AddRange(page.Items);
            after = page.NextCursor;
        }
        while (after is not null);

        return rows;
    }
}
