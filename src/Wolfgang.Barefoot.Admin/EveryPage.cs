using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Admin;

/// <summary>
/// Reads a paged list of the API to its end (ADR 0012 §5) and writes one line per row, so a verb that
/// lists something lists all of it, however many pages that takes.
/// </summary>
internal static class EveryPage
{
    /// <summary>
    /// The rows asked for on each page: the API's cap, so a long list takes as few calls as it can.
    /// </summary>
    internal const int Size = 200;



    /// <summary>
    /// Asks for the first page, then for each next page while the API names one, and writes every row
    /// as it arrives.
    /// </summary>
    /// <typeparam name="T">The record each row is returned as.</typeparam>
    /// <param name="output">Where the lines are written.</param>
    /// <param name="list">Reads one page.</param>
    /// <param name="line">What is written for one row.</param>
    /// <param name="cancellationToken">Stops the calls.</param>
    public static async Task WriteAsync<T>
    (
        TextWriter output,
        Func<PageRequest, CancellationToken, Task<Page<T>>> list,
        Func<T, string> line,
        CancellationToken cancellationToken
    )
    {
        string? after = null;

        do
        {
            var page = await list(new PageRequest(After: after, Size: Size), cancellationToken).ConfigureAwait(false);

            foreach (var row in page.Items)
            {
                await output
                    .WriteLineAsync(line(row))
                    .ConfigureAwait(false);
            }

            after = page.NextCursor;
        }
        while (after is not null);
    }
}
