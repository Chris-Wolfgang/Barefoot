using Microsoft.Playwright;
using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Obe.Lookups;

/// <summary>
/// Tells what kind of trouble a lookup that threw met, so that a run the breaker stops is aborted
/// with that kind (ADR 0003; <see cref="AbortRunRequest"/>).
/// </summary>
public static class FailureKinds
{
    /// <summary>
    /// The kind of trouble a failed lookup met.
    /// </summary>
    /// <param name="exception">What the lookup threw.</param>
    /// <returns>
    /// The kind a <see cref="BookingSiteException"/> names; <see cref="AbortKind.SiteNotResponding"/>
    /// for a wait that ran out of time or a browser failure; otherwise <see langword="null"/>, when
    /// the kind cannot be told.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
    public static AbortKind? Of(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        return exception switch
        {
            BookingSiteException site => site.Kind,
            TimeoutException or PlaywrightException => AbortKind.SiteNotResponding,
            _ => null,
        };
    }
}
