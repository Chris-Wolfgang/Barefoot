using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Contracts.Runs;

/// <summary>
/// The body of <c>POST /runs/{id}/abort</c>: the worker stopped the run, and the rest waits for a
/// resume (DESIGN §5).
/// </summary>
/// <param name="Reason">Why the worker stopped. Shown to an Admin only (ADR 0006).</param>
/// <param name="Kind">
/// What kind of trouble it was, which picks the plain note an Editor sees, or <see langword="null"/>
/// when the worker cannot tell; the note then only says that the run stopped early.
/// </param>
public sealed record AbortRunRequest
(
    string Reason,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    AbortKind? Kind = null
);
