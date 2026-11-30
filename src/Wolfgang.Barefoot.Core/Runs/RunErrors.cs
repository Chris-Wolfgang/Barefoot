using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The error codes of the run lifecycle.
/// </summary>
public static class RunErrors
{
    /// <summary>
    /// A new run was asked for while a worker holds a lease on the run before it (ADR 0019 §6).
    /// Nothing was changed.
    /// </summary>
    public static readonly ErrorCode InProgress =
        new("run.in_progress", 409, "A worker is working on a run at this moment. Start a new run when it has finished.");
}
