using System.Net;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.ApiClient;

/// <summary>
/// The API answered a call with a status that is not a success.
/// </summary>
// RCS1194 asks for the three standard constructors. None of them takes the status, and an exception
// of this type without one would say nothing about the answer.
#pragma warning disable RCS1194
public sealed class ApiCallException : Exception
#pragma warning restore RCS1194
{
    /// <summary>
    /// Makes the exception.
    /// </summary>
    /// <param name="status">The status the API answered with.</param>
    /// <param name="problem">The problem details it sent, or <see langword="null"/> when the body was not one.</param>
    public ApiCallException(HttpStatusCode status, ProblemResponse? problem)
        : this(status, problem, retryAt: null)
    {
    }



    /// <summary>
    /// Makes the exception for an answer that said when to try again.
    /// </summary>
    /// <param name="status">The status the API answered with.</param>
    /// <param name="problem">The problem details it sent, or <see langword="null"/> when the body was not one.</param>
    /// <param name="retryAt">The instant its <c>Retry-After</c> header named, or <see langword="null"/> when it named none.</param>
    public ApiCallException(HttpStatusCode status, ProblemResponse? problem, DateTimeOffset? retryAt)
        : base(MessageOf(status, problem))
    {
        Status = status;
        Problem = problem;
        RetryAt = retryAt;
    }



    /// <summary>The status the API answered with.</summary>
    public HttpStatusCode Status { get; }



    /// <summary>The problem details the API sent, or <see langword="null"/> when the body was not one.</summary>
    public ProblemResponse? Problem { get; }



    /// <summary>
    /// The instant the answer's <c>Retry-After</c> header named, or <see langword="null"/> when it named
    /// none. A used-up free allowance names the instant it resets (API-CONVENTIONS, Readiness).
    /// </summary>
    public DateTimeOffset? RetryAt { get; }



    private static string MessageOf(HttpStatusCode status, ProblemResponse? problem)
    {
        return problem is null
            ? $"The API answered {(int)status}."
            : $"The API answered {(int)status} ({problem.Code}): {problem.Detail}";
    }
}
