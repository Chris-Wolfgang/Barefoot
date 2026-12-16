namespace Wolfgang.Barefoot.Obe.Pacing;

/// <summary>
/// Decides when the site is unhappy enough to stop the run: it counts the lookups that failed in a
/// row and trips when the count reaches the limit (DESIGN §5; Barefoot#86). A lookup that succeeds
/// starts the count again. Room and flight lookups share one breaker, as they share one
/// <see cref="LookupPacer"/>.
/// </summary>
/// <remarks>
/// <para>
/// A tripped breaker stays tripped: the scraper aborts the run and exits with
/// <c>BreakerTripped</c>, and the rest of the work waits for a resume. A lookup the operator
/// cancelled is neither a success nor a failure and is not recorded.
/// </para>
/// <para>
/// It is not safe for two lookups at once, which the scraper never runs.
/// </para>
/// </remarks>
public sealed class LookupBreaker
{
    private readonly int _failuresToTrip;



    /// <summary>
    /// Creates a breaker.
    /// </summary>
    /// <param name="failuresToTrip">How many lookups must fail in a row to trip it; at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="failuresToTrip"/> is less than 1.</exception>
    public LookupBreaker(int failuresToTrip)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(failuresToTrip, 1);

        _failuresToTrip = failuresToTrip;
    }



    /// <summary>
    /// How many lookups have failed since the last one that succeeded.
    /// </summary>
    public int FailuresInARow { get; private set; }



    /// <summary>
    /// Whether the run must stop: <see cref="FailuresInARow"/> has reached the limit.
    /// </summary>
    public bool IsTripped => FailuresInARow >= _failuresToTrip;



    /// <summary>
    /// Records a lookup that succeeded, which starts the count again unless the breaker has tripped.
    /// </summary>
    public void LookupSucceeded()
    {
        if (!IsTripped)
        {
            FailuresInARow = 0;
        }
    }



    /// <summary>
    /// Records a lookup that failed.
    /// </summary>
    public void LookupFailed() => FailuresInARow++;
}
