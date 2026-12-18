using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// How a run ends, written in one go (<see cref="IRunStore.CloseAsync"/>).
/// </summary>
public sealed record RunClosure
{
    /// <summary>The run.</summary>
    public required Guid RunId { get; init; }



    /// <summary>How the run ended. Never in progress.</summary>
    public required RunStatus Status { get; init; }



    /// <summary>When the run ended.</summary>
    public required DateTimeOffset FinishedUtc { get; init; }



    /// <summary>
    /// Why the worker stopped early, or <see langword="null"/> when the run was finished in the
    /// ordinary way.
    /// </summary>
    public string? AbortReason { get; init; }



    /// <summary>
    /// What kind of trouble made the worker stop, or <see langword="null"/> when it did not stop the
    /// run or could not tell.
    /// </summary>
    public AbortKind? AbortKind { get; init; }



    /// <summary>How the run went for each of its searches, by the id of the search.</summary>
    public required IReadOnlyDictionary<Guid, RunStatus> Outcomes { get; init; }
}
