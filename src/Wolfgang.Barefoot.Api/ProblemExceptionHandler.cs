using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Answers every exception a call ends in with a problem detail (ADR 0012 §1): the error code a
/// service refused with, <c>400 request.malformed</c> for a request the host could not read, or
/// <c>500 internal.error</c> for a failure nobody foresaw. A failure nobody foresaw is also logged,
/// with the exception and the trace id its problem detail reports, so the operator can find it.
/// </summary>
internal sealed class ProblemExceptionHandler : IExceptionHandler
{
    private readonly ILogger _logger;



    /// <summary>
    /// Makes the handler with the logger a failure nobody foresaw is written to.
    /// </summary>
    /// <param name="logger">Where a failure nobody foresaw is logged.</param>
    public ProblemExceptionHandler(ILogger<ProblemExceptionHandler> logger)
        : this((ILogger)logger)
    {
    }



    /// <summary>
    /// Makes the handler with any logger, so a test can read what it logs.
    /// </summary>
    /// <param name="logger">Where a failure nobody foresaw is logged.</param>
    internal ProblemExceptionHandler(ILogger logger)
    {
        _logger = logger;
    }



    /// <summary>
    /// Makes the handler with a logger that keeps nothing, for tests that only read the response.
    /// </summary>
    internal ProblemExceptionHandler()
        : this(NullLogger.Instance)
    {
    }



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

        if (!IsForeseen(exception, httpContext))
        {
            _logger.LogError(exception, "The call failed in a way nobody foresaw; its problem detail reports trace id {TraceId}", traceId);
        }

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
    /// Whether <paramref name="exception"/> is one the API expects and answers on purpose, so it is
    /// not logged as an error: a refusal, a request the host could not read, or a call its caller gave up on.
    /// </summary>
    /// <param name="exception">What the call failed with.</param>
    /// <param name="httpContext">The call.</param>
    internal static bool IsForeseen(Exception exception, HttpContext httpContext)
    {
        return exception switch
        {
            ErrorCodeException => true,
            BadHttpRequestException => true,
            OperationCanceledException => httpContext.RequestAborted.IsCancellationRequested,
            _ => false,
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
