namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// The runs and what they are made from, as the run lifecycle needs them (ADR 0003; DESIGN §5).
/// </summary>
/// <remarks>
/// The store decides nothing. Which searches a run covers, whether a run may start and how it ended
/// are worked out by the caller.
/// </remarks>
public interface IRunStore
{
    /// <summary>
    /// Every active search, in the order they were created, with each resort as the catalog knows it now.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken);



    /// <summary>
    /// The run that was started last, or <see langword="null"/> when there is no run.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken);



    /// <summary>
    /// Creates a run in progress with its whole work list, and closes the earlier run it names, in
    /// one transaction.
    /// </summary>
    /// <param name="run">What the run is created from.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The id of the new run.</returns>
    Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken);
}
