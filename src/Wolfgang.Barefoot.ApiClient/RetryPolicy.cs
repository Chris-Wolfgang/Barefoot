using System.Net;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// When a failed call is sent again, and how long the client waits first (ADR 0010 §7, within the
/// budget of ADR 0001 §1).
/// </summary>
/// <remarks>
/// <para>
/// A call that is safe to repeat (a <c>GET</c>, or a change that names its version) is sent again
/// after a connection failure, a timeout, or a readiness <c>503</c> that will pass. Any other call is
/// sent again only when it provably never reached the API: the connection could not be opened, or
/// the answer was such a <c>503</c>. After a timeout or a dropped answer it is not repeated.
/// </para>
/// <para>
/// Only <c>database.waking</c> and <c>database.unavailable</c> pass: the first is the database
/// resuming, and the API probes the second again on the next request. The other readiness states
/// (the allowance used up, a migration missing, a newer schema) last far longer than the budget, so
/// the caller hears of them at once.
/// </para>
/// </remarks>
internal static class RetryPolicy
{
    /// <summary>How many times a call is sent again at most: <c>MaxRetryCount</c> of ADR 0001 §1.</summary>
    internal const int MaxRetryCount = 8;

    /// <summary>The longest wait between two sends: <c>MaxRetryDelaySeconds</c> of ADR 0001 §1.</summary>
    internal static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(20);



    /// <summary>
    /// The wait before send number <paramref name="retry"/> + 1: one second, doubling, at most
    /// <see cref="MaxDelay"/>.
    /// </summary>
    /// <param name="retry">Which repeat this is, from 1.</param>
    internal static TimeSpan DelayBefore(int retry)
    {
        var seconds = Math.Pow(2, retry - 1);

        return seconds >= MaxDelay.TotalSeconds
            ? MaxDelay
            : TimeSpan.FromSeconds(seconds);
    }



    /// <summary>
    /// Whether a send that failed with <paramref name="failure"/> never reached the API.
    /// </summary>
    /// <param name="failure">What the send threw.</param>
    internal static bool NeverArrived(HttpRequestException failure)
    {
        return failure.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError;
    }



    /// <summary>
    /// Whether an answer is a readiness <c>503</c> that will pass, which the API sent without
    /// touching the call.
    /// </summary>
    /// <param name="status">The answer's status.</param>
    /// <param name="problem">Its problem details, or <see langword="null"/>.</param>
    internal static bool IsPassingReadiness(HttpStatusCode status, ProblemResponse? problem)
    {
        return status == HttpStatusCode.ServiceUnavailable
            && (string.Equals(problem?.Code, DatabaseErrors.Waking.Name, StringComparison.Ordinal)
                || string.Equals(problem?.Code, DatabaseErrors.Unavailable.Name, StringComparison.Ordinal));
    }
}
