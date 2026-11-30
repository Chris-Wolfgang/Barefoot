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
    /// The run that was left in progress and is closed as incomplete by this one (ADR 0019 §6), or
    /// <see langword="null"/> when there is none.
    /// </summary>
    public Guid? EarlierRunToClose { get; init; }



    /// <summary>Every active search: the ones the run covers and the ones it leaves out.</summary>
    public required IReadOnlyList<NewRunSearch> Searches { get; init; }



    /// <summary>The work list of the searches the run covers.</summary>
    public required Expansion Expansion { get; init; }
}
