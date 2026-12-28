using Microsoft.AspNetCore.Diagnostics;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// Gives a problem detail to an answer that would leave with a status and no body: the <c>400</c> of
/// a request body the host could not read, the <c>401</c> of
/// a request nobody is signed in for, the <c>403</c> of a caller the endpoint does not allow, the
/// <c>404</c> of an address no route answers at, the <c>405</c> of a method the address does not
/// take, the <c>406</c> of an answer in no media type the caller accepts, the <c>413</c> of a body
/// larger than the host takes, and the <c>415</c> of a body of a content type the address does not
/// take. None is an exception, so <see cref="ProblemExceptionHandler"/> never sees them.
/// </summary>
internal static class BareStatusProblems
{
    /// <summary>
    /// The error code of a status the host answers with by itself, or <see langword="null"/> for a
    /// status that has none.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    internal static ErrorCode? CodeOf(int status)
    {
        return status switch
        {
            StatusCodes.Status400BadRequest => GeneralErrors.Malformed,
            StatusCodes.Status401Unauthorized => GeneralErrors.NotSignedIn,
            StatusCodes.Status403Forbidden => GeneralErrors.Forbidden,
            StatusCodes.Status404NotFound => GeneralErrors.NoSuchRoute,
            StatusCodes.Status405MethodNotAllowed => GeneralErrors.MethodNotAllowed,
            StatusCodes.Status406NotAcceptable => GeneralErrors.NotAcceptable,
            StatusCodes.Status413PayloadTooLarge => GeneralErrors.TooLarge,
            StatusCodes.Status415UnsupportedMediaType => GeneralErrors.UnsupportedMediaType,
            _ => null,
        };
    }



    /// <summary>
    /// Writes the problem detail of the response's status. A status with no code is left as it is.
    /// </summary>
    /// <param name="context">The call, which has a status of 400 or above and no body.</param>
    public static Task WriteAsync(StatusCodeContext context)
    {
        var httpContext = context.HttpContext;

        return CodeOf(httpContext.Response.StatusCode) is { } code
            ? ProblemWriter.WriteAsync
            (
                httpContext,
                Problems.Of(code, ProblemExceptionHandler.TraceIdOf(httpContext)),
                httpContext.RequestAborted
            )
            : Task.CompletedTask;
    }
}
