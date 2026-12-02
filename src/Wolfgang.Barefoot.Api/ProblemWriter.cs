using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Writes a problem detail as the response of a call (ADR 0012 §1). Every error the API answers with
/// leaves through here, so each has the same media type and the same shape.
/// </summary>
internal static class ProblemWriter
{
    /// <summary>The media type of a problem detail.</summary>
    internal const string ContentType = "application/problem+json";



    /// <summary>
    /// Sets the status of the response to the problem's and writes the problem as its body.
    /// </summary>
    /// <param name="httpContext">The call.</param>
    /// <param name="problem">What to answer with.</param>
    /// <param name="cancellationToken">Stops the write when the caller has gone.</param>
    public static Task WriteAsync
    (
        HttpContext httpContext,
        ProblemResponse problem,
        CancellationToken cancellationToken
    )
    {
        httpContext.Response.StatusCode = problem.Status;

        return httpContext
            .Response
            .WriteAsJsonAsync
            (
                problem,
                ContractsJson.Default.ProblemResponse,
                ContentType,
                cancellationToken
            );
    }
}
