namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Everything a run is created from, written in one go (<see cref="IRunStore.CreateAsync"/>): a run
/// knows its whole work list when it is created (DESIGN §5).
/// </summary>
public sealed record NewRun
{
    /// <summary>What started the run, as the caller named it.</summary>
    public required string Trigger { get; init; }



    /// <summary>When the run starts.</summary>
    public required DateTimeOffset StartedUtc { get; init; }



    /// <summary>
    /// The run that was left in progress and is closed by this one (ADR 0019 §6), or
    /// <see langword="null"/> when there is none. A run that is already finished stays as it is.
    /// </summary>
    public Guid? EarlierRunToClose { get; init; }



    /// <summary>
    /// How the earlier run ends when it is still in progress: as failed, with the outcome of each of
    /// its searches and every lease in it given back, in the same save as the new run. It names
    /// <see cref="EarlierRunToClose"/>, and is <see langword="null"/> when there is no earlier run
    /// to close.
    /// </summary>
    public RunClosure? EarlierRunClosure { get; init; }



    /// <summary>Every active search: the ones the run covers and the ones it leaves out.</summary>
    public required IReadOnlyList<NewRunSearch> Searches { get; init; }



    /// <summary>The work list of the searches the run covers.</summary>
    public required Expansion Expansion { get; init; }
}
