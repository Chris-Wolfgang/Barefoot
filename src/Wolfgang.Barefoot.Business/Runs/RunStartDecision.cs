namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// What a request for a new run leads to, given the run before it (<see cref="RunStart"/>; ADR 0019).
/// </summary>
public enum RunStartDecision
{
    /// <summary>No decision was made. It is what a value nobody set holds.</summary>
    NotSet = 0,

    /// <summary>The new run starts. There is no earlier run, or the earlier run is finished.</summary>
    Start = 1,

    /// <summary>
    /// The earlier run was left in progress and no worker is working on it: it is closed as
    /// incomplete, and the new run starts (ADR 0019 §6).
    /// </summary>
    CloseEarlierAndStart = 2,

    /// <summary>
    /// A worker is working on the earlier run at this moment. The new run is refused with <c>409</c>.
    /// </summary>
    Refuse = 3,
}
