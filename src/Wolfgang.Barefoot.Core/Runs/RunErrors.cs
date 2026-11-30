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



    /// <summary>There is no run with the id that was given.</summary>
    public static readonly ErrorCode NotFound =
        new("run.not_found", 404, "There is no run {0}.");



    /// <summary>
    /// Work was asked of a run that is finished. A finished run hands out nothing until it is resumed.
    /// </summary>
    public static readonly ErrorCode NotInProgress =
        new("run.not_in_progress", 409, "The run {0} is not in progress.");
}
