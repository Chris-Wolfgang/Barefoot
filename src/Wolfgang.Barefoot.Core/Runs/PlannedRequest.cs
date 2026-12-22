namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// One room lookup a run will perform, shared by every search that wants it.
/// </summary>
/// <param name="Key">What is looked up.</param>
/// <param name="RunOrder">
/// When it is handed out relative to the others: the highest run order among the searches that want
/// it (ADR 0004 §1).
/// </param>
public sealed record PlannedRequest(LookupKey Key, int RunOrder)
{
    /// <summary>
    /// Where the search that gives the lookup its run order comes among the searches of the run, 0 for
    /// the first. Among lookups of the same run order the lower rank is handed out first, so equal run
    /// orders run in the order the searches were given (DESIGN §4; Barefoot#72).
    /// </summary>
    public int SearchRank { get; init; }
}
