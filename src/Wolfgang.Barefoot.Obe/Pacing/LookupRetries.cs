using Wolfgang.Barefoot.Obe.Lookups;

namespace Wolfgang.Barefoot.Obe.Pacing;

/// <summary>
/// Runs one lookup with its retries, each try paced like any other lookup (DESIGN §5; Barefoot#86).
/// </summary>
public static class LookupRetries
{
    /// <summary>
    /// Runs a lookup, and runs it again up to <paramref name="retries"/> more times while it fails.
    /// Every try first waits its turn on <paramref name="pacer"/> and tells it when it ended, so a
    /// retry keeps the same distance from the site as a new lookup. A cancellation the operator
    /// asked for is never retried (<see cref="LookupEndings.Of"/>).
    /// </summary>
    /// <typeparam name="T">What the lookup returns.</typeparam>
    /// <param name="lookup">The lookup, given the token the operator cancels.</param>
    /// <param name="retries">How many times a failed lookup is tried again; 0 for none.</param>
    /// <param name="pacer">The run's pacer.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>What the first try that succeeded returned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lookup"/> or <paramref name="pacer"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="retries"/> is negative.</exception>
    /// <exception cref="OperationCanceledException">The operator stopped the scraper.</exception>
    /// <remarks>When the last try fails, its exception leaves here.</remarks>
    public static async Task<T> RunAsync<T>
    (
        Func<CancellationToken, Task<T>> lookup,
        int retries,
        LookupPacer pacer,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentOutOfRangeException.ThrowIfNegative(retries);
        ArgumentNullException.ThrowIfNull(pacer);

        var tried = 0;
        while (true)
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await pacer.WaitTurnAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
                return await lookup(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (tried < retries && LookupEndings.Of(exception, cancellationToken) == LookupEnding.Failed)
            {
                // Tried again on the next pass, after the pause.
                tried++;
            }
            finally
            {
                pacer.LookupEnded();
            }
        }
    }
}
