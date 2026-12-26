using System.Globalization;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Runs one wait on the page, such as waiting for the room list to load, under both the operator's
/// cancellation token and a time limit (Barefoot#87). The operator's cancellation reaches the wait at once
/// and leaves as an <see cref="OperationCanceledException"/> for that token; running out of time
/// leaves as a <see cref="TimeoutException"/>, so <see cref="LookupEndings.Of"/> calls it a failed
/// lookup, never a cancelled one.
/// </summary>
public static class PageWaits
{
    /// <summary>
    /// Runs a wait.
    /// </summary>
    /// <typeparam name="T">What the wait returns.</typeparam>
    /// <param name="what">What is waited for, for the timeout's message, for example <c>the room list</c>.</param>
    /// <param name="wait">The wait, given a token that is cancelled when either the operator stops or time runs out.</param>
    /// <param name="limit">How long the wait may take.</param>
    /// <param name="clock">The clock the limit is measured on.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>What the wait returned.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is not positive.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <exception cref="TimeoutException">The wait took longer than <paramref name="limit"/>.</exception>
    public static async Task<T> RunAsync<T>
    (
        string what,
        Func<CancellationToken, Task<T>> wait,
        TimeSpan limit,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(what);
        ArgumentNullException.ThrowIfNull(wait);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(limit, TimeSpan.Zero);

        cancellationToken.ThrowIfCancellationRequested();

        using var timer = new CancellationTokenSource(limit, clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timer.Token);

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            return await wait(either.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timer.IsCancellationRequested)
        {
            throw new TimeoutException
            (
                string.Create(CultureInfo.InvariantCulture, $"Waited {limit.TotalSeconds:0.#} s for {what}.")
            );
        }
    }
}
