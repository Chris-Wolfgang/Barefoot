using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Answers every exception a call ends in with a problem detail (ADR 0012 §1): the error code a
/// service refused with, <c>400 request.malformed</c> for a request the host could not read, or
/// <c>500 internal.error</c> for a failure nobody foresaw.
/// </summary>
internal sealed class ProblemExceptionHandler : IExceptionHandler
{
    /// <summary>
    /// Writes the problem detail of <paramref name="exception"/> as the response.
    /// </summary>
    /// <param name="httpContext">The call that failed.</param>
    /// <param name="exception">What it failed with.</param>
    /// <param name="cancellationToken">Stops the write when the caller has gone.</param>
    /// <returns><see langword="true"/>: every exception is answered here.</returns>
    public async ValueTask<bool> TryHandleAsync
    (
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        var traceId = TraceIdOf(httpContext);

        // Stryker disable once Boolean : which context the rest of the method resumes on (ConfigureAwait) changes nothing a test can see.
        await ProblemWriter
            .WriteAsync
            (
                httpContext,
                ProblemOf(exception, traceId),
                cancellationToken
            )
            .ConfigureAwait(false);

        return true;
    }



    /// <summary>
    /// The problem detail of an exception. A refusal says what happened, and so does a request the host
    /// could not read; anything else tells the caller the trace id and no more.
    /// </summary>
    /// <param name="exception">What the call failed with.</param>
    /// <param name="traceId">The id every log entry of the call carries.</param>
    internal static ProblemResponse ProblemOf(Exception exception, string traceId)
    {
        return exception switch
        {
            ErrorCodeException refusal => Problems.Of(refusal, traceId),
            BadHttpRequestException => Problems.Of(GeneralErrors.Malformed, traceId),
            _ => Problems.Unhandled(traceId),
        };
    }



    /// <summary>
    /// The id every log entry of a call carries: the id of the trace the call belongs to, or the
    /// server's own id for the call when nothing is tracing it.
    /// </summary>
    /// <param name="httpContext">The call.</param>
    internal static string TraceIdOf(HttpContext httpContext)
    {
        return Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
    }
}
