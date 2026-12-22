namespace Wolfgang.Barefoot.Scraper;

/// <summary>
/// What the verbs of one <c>bf-scraper</c> process opened, such as Chromium, kept so that
/// <see cref="Program"/> closes it when the verb is done, whatever the verb did.
/// </summary>
internal sealed class OpenedSites : IAsyncDisposable
{
    private readonly List<IAsyncDisposable> _opened = [];



    /// <summary>
    /// Opens something and keeps it, to be closed with the rest.
    /// </summary>
    /// <typeparam name="T">What is opened.</typeparam>
    /// <param name="open">Opens it.</param>
    /// <param name="cancellationToken">The operator's stop, handed to <paramref name="open"/>.</param>
    /// <returns>What was opened.</returns>
    public async Task<T> OpenAsync<T>(Func<CancellationToken, Task<T>> open, CancellationToken cancellationToken)
        where T : IAsyncDisposable
    {
        var opened = await open(cancellationToken).ConfigureAwait(false);
        _opened.Add(opened);

        return opened;
    }



    /// <summary>
    /// Closes everything that was opened, the last first.
    /// </summary>
    /// <returns>A task that completes when everything has closed.</returns>
    public async ValueTask DisposeAsync()
    {
        for (var index = _opened.Count - 1; index >= 0; index--)
        {
            await _opened[index].DisposeAsync().ConfigureAwait(false);
        }
    }
}
