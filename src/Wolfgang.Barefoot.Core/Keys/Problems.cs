using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Core.Keys;

/// <summary>
/// Writes the problem detail of an error (ADR 0012 §1). Every error the API answers with is made
/// here, so a handler picks an <see cref="ErrorCode"/> and never a status or a message of its own.
/// </summary>
public static class Problems
{
    /// <summary>
    /// The problem detail of an error a service refused with.
    /// </summary>
    /// <param name="refusal">What the service threw.</param>
    /// <param name="traceId">The id every log entry of the call carries.</param>
    /// <exception cref="ArgumentException">The trace id is empty.</exception>
    public static ProblemResponse Of(ErrorCodeException refusal, string traceId)
    {
        ArgumentNullException.ThrowIfNull(refusal);

        return Write(refusal.Code, refusal.Message, traceId);
    }



    /// <summary>
    /// The problem detail of an error code.
    /// </summary>
    /// <param name="code">The error.</param>
    /// <param name="traceId">The id every log entry of the call carries.</param>
    /// <param name="arguments">One value per placeholder of the code's message, in order.</param>
    /// <exception cref="ArgumentException">
    /// The trace id is empty, or the number of values differs from what the code takes.
    /// </exception>
    public static ProblemResponse Of
    (
        ErrorCode code,
        string traceId,
        params object?[] arguments
    )
    {
        ArgumentNullException.ThrowIfNull(code);

        return Write(code, code.Format(arguments), traceId);
    }



    /// <summary>
    /// The problem detail of a failure nobody foresaw: <c>500 internal.error</c>. It carries the
    /// trace id and nothing of the exception.
    /// </summary>
    /// <param name="traceId">The id every log entry of the call carries.</param>
    /// <exception cref="ArgumentException">The trace id is empty.</exception>
    public static ProblemResponse Unhandled(string traceId)
    {
        return Of(GeneralErrors.Internal, traceId, traceId);
    }



    /// <summary>
    /// The name of a severity as a problem detail carries it: lower-case.
    /// </summary>
    /// <param name="severity">The severity.</param>
    public static string NameOf(ErrorSeverity severity)
    {
        return severity
            .ToString()
            .ToLowerInvariant();
    }



    /// <summary>
    /// The problem detail of a code with its message already written.
    /// </summary>
    /// <exception cref="ArgumentException">The trace id is empty.</exception>
    private static ProblemResponse Write(ErrorCode code, string detail, string traceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(traceId);

        return new ProblemResponse
        (
            $"errors#{code.Anchor}",
            code.Status,
            detail,
            code.Name,
            NameOf(code.Severity),
            traceId
        );
    }
}
