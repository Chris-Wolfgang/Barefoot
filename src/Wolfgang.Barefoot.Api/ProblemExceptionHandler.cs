using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Answers every exception a call ends in with a problem detail (ADR 0012 §1): the error code a
/// service refused with, or <c>500 internal.error</c> for a failure nobody foresaw.
/// </summary>
internal sealed class ProblemExceptionHandler : IExceptionHandler
{
    /// <summary>The media type of a problem detail.</summary>
    internal const string ContentType = "application/problem+json";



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

        // Only a refusal says what happened. Anything else tells the caller the trace id and no more.
        var problem = exception is ErrorCodeException refusal
            ? Problems.Of(refusal, traceId)
            : Problems.Unhandled(traceId);

        httpContext.Response.StatusCode = problem.Status;

        await httpContext
            .Response
            .WriteAsJsonAsync
            (
                problem,
                ContractsJson.Default.ProblemResponse,
                ContentType,
                cancellationToken
            )
            .ConfigureAwait(false);

        return true;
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
