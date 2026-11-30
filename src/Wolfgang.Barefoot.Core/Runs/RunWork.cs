using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Where the work of a run stands, as ending the run needs to know it (<see cref="IRunStore"/>).
/// </summary>
/// <param name="CoveredSearchIds">The searches the run covers, by id.</param>
/// <param name="SkippedSearchIds">The searches the run left out, by id. They have no lookups.</param>
/// <param name="Work">Where each room lookup and each flight set of the run stands, each once.</param>
/// <param name="Wanted">
/// One entry per search and piece of work it wants. A piece several searches share is named once
/// for each of them.
/// </param>
public sealed record RunWork
(
    IReadOnlyList<Guid> CoveredSearchIds,
    IReadOnlyList<Guid> SkippedSearchIds,
    IReadOnlyList<WorkStatus> Work,
    IReadOnlyList<SearchWork> Wanted
);
