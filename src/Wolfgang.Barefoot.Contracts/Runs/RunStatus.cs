namespace Wolfgang.Barefoot.Contracts.Runs;

/// <summary>
/// The state of a run, and the outcome of a run for one search (DESIGN §1 and §5).
/// </summary>
public enum RunStatus
{
    /// <summary>Work is still being handed out. At most one run is in progress at a time.</summary>
    InProgress = 0,

    /// <summary>Every lookup was done.</summary>
    Complete = 1,

    /// <summary>
    /// Some lookups were done and some were not. While it is the last run, it can be resumed to do
    /// the rest (ADR 0019).
    /// </summary>
    Incomplete = 2,

    /// <summary>
    /// The run did not produce results, or it ended without finishing because a newer run started
    /// (ADR 0019 §6). A run a newer one closed keeps the results it has, and is never resumed.
    /// </summary>
    Failed = 3,
}
