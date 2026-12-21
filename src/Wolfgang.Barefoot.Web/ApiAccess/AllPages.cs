using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// Reads a whole list for a picker, which has no pages: the largest page the API gives, then the ones
/// after it. One request is enough for any list of up to <see cref="PageSize.Max"/> entries.
/// </summary>
internal static class AllPages
{
    /// <summary>
    /// Every entry of a list, in the API's own order.
    /// </summary>
    /// <param name="read">Asks the API for one page.</param>
    /// <typeparam name="T">The entries.</typeparam>
    public static async Task<IReadOnlyList<T>> ReadAsync<T>(Func<PageRequest, Task<Page<T>>> read)
    {
        var all = new List<T>();
        string? after = null;

        do
        {
            var page = await read(new PageRequest(After: after, Size: PageSize.Max)).ConfigureAwait(true);
            all.AddRange(page.Items);
            after = page.NextCursor;
        }
        while (after is not null);

        return all;
    }
}
