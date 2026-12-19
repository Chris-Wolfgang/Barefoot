using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The error codes of the run lifecycle.
/// </summary>
public static class RunErrors
{
    /// <summary>
    /// A new run or a resume was asked for while a worker is on the run before it: it holds a lease,
    /// or claimed work less than one lease length ago (ADR 0019 §6; ADR 0020).
    /// Nothing was changed.
    /// </summary>
    public static readonly ErrorCode InProgress =
        new("run.in_progress", 409, "A worker is working on a run at this moment. Start a new run when it has finished.");



    /// <summary>
    /// A resume was asked for when there is nothing to resume: the last run succeeded, or there is
    /// no run (DESIGN §5). Nothing was changed.
    /// </summary>
    public static readonly ErrorCode NothingToResume =
        new("run.nothing_to_resume", 404, "There is no unfinished run to resume.");



    /// <summary>There is no run with the id that was given.</summary>
    public static readonly ErrorCode NotFound =
        new("run.not_found", 404, "There is no run {0}.");



    /// <summary>
    /// Work was asked of a run that is finished. A finished run hands out nothing until it is resumed.
    /// </summary>
    public static readonly ErrorCode NotInProgress =
        new("run.not_in_progress", 409, "The run {0} is not in progress.");



    /// <summary>The run has no room lookup or flight set with the id that was given.</summary>
    public static readonly ErrorCode WorkNotFound =
        new("run.work_not_found", 404, "There is no lookup {0} in the run {1}.");



    /// <summary>
    /// A reported result says none or several of: what was found, an error, "not available".
    /// </summary>
    public static readonly ErrorCode ResultInvalid =
        new("run.result_invalid", 422, "A result says exactly one of: what was found, an error, or that the site does not offer it.");



    /// <summary>
    /// A result was reported again for an attempt with a different body than the first time
    /// (ADR 0003). Nothing was changed.
    /// </summary>
    public static readonly ErrorCode ResultConflict =
        new("run.result_conflict", 422, "A different result is already stored for this attempt.");



    /// <summary>
    /// A result was reported for an attempt that is not the current one, or whose lease ran out
    /// (ADR 0003). Nothing was changed.
    /// </summary>
    public static readonly ErrorCode AttemptSuperseded =
        new("run.attempt_superseded", 409, "The attempt is no longer the current one. The result was not stored.");


    /// <summary>
    /// A search was named that is not part of the run. Its arguments are the search and the run.
    /// </summary>
    public static readonly ErrorCode SearchNotFound =
        new("run.search_not_found", 404, "There is no search {0} in the run {1}.");



    /// <summary>
    /// <c>complete</c> named a search that still has lookups waiting in the run. Its arguments are
    /// the search and how many lookups wait.
    /// </summary>
    public static readonly ErrorCode SearchNotSettled =
        new("run.search_not_settled", 409, "The search {0} still has {1} lookups waiting. Its digest is made once each has a result or an error.");
}
