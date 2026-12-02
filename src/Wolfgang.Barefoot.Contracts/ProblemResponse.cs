namespace Wolfgang.Barefoot.Contracts;

/// <summary>
/// The body of every error the API answers with: a problem detail (<c>application/problem+json</c>)
/// with the three members every one of them carries (ADR 0012 §1).
/// </summary>
/// <param name="Type">Where the error is described: the catalogue of errors, at this code's anchor.</param>
/// <param name="Status">The HTTP status, the same as the response's.</param>
/// <param name="Detail">The message for a person. For an error nobody foresaw it holds the trace id and nothing else about the failure.</param>
/// <param name="Code">The stable name a client branches on, for example <c>search.name_taken</c>.</param>
/// <param name="Severity">How serious it is for whoever receives it: <c>information</c>, <c>warning</c> or <c>error</c>.</param>
/// <param name="TraceId">The id every log entry of the call carries.</param>
public sealed record ProblemResponse
(
    string Type,
    int Status,
    string Detail,
    string Code,
    string Severity,
    string TraceId
);
