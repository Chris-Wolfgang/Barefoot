namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Decides how a lookup that threw has ended, and closes what a lookup opened without hiding why it
/// ended (Barefoot#87).
/// </summary>
public static class LookupEndings
{
    /// <summary>
    /// Decides how a lookup ended. Only a cancellation the caller asked for is
    /// <see cref="LookupEnding.Cancelled"/>: a <see cref="TimeoutException"/>, or an
    /// <see cref="OperationCanceledException"/> raised while <paramref name="cancellationToken"/> was not
    /// cancelled (a browser wait that timed out), is <see cref="LookupEnding.Failed"/>.
    /// </summary>
    /// <param name="exception">What the lookup threw.</param>
    /// <param name="cancellationToken">The token the operator cancels to stop the scraper.</param>
    /// <returns>How the lookup ended.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    public static LookupEnding Of(Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception is OperationCanceledException && cancellationToken.IsCancellationRequested
            ? LookupEnding.Cancelled
            : LookupEnding.Failed;
    }



    /// <summary>
    /// The sentence a failed lookup reports: the kind of exception and its message, for example
    /// <c>TimeoutException: The room list did not load in 45 s.</c>
    /// </summary>
    /// <param name="exception">What the lookup threw.</param>
    /// <returns>The sentence.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    public static string Describe(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return $"{exception.GetType().Name}: {exception.Message}";
    }



    /// <summary>
    /// Runs a lookup, then closes what it opened, so that a failure to close never replaces the
    /// lookup's own error. When the lookup threw, that exception is the one that leaves here and an
    /// error from closing is dropped; when the lookup succeeded, an error from closing leaves here.
    /// </summary>
    /// <typeparam name="T">What the lookup returns.</typeparam>
    /// <param name="lookup">The lookup.</param>
    /// <param name="close">Closes what the lookup opened, such as the page.</param>
    /// <returns>What the lookup returned.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    public static async Task<T> RunThenCloseAsync<T>(Func<Task<T>> lookup, Func<ValueTask> close)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        ArgumentNullException.ThrowIfNull(close);

        T result;

        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            result = await lookup().ConfigureAwait(false);
        }
        catch
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await CloseQuietlyAsync(close).ConfigureAwait(false);
            throw;
        }

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await close().ConfigureAwait(false);

        return result;
    }



#pragma warning disable CA1031 // The lookup's own error is already on its way out; a close error must not replace it.
    private static async Task CloseQuietlyAsync(Func<ValueTask> close)
    {
        try
        {
            // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
            await close().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Dropped on purpose: see RunThenCloseAsync.
        }
    }
#pragma warning restore CA1031
}
