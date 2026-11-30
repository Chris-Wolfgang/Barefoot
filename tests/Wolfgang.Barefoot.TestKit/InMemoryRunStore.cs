using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Runs;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The run store held in memory, for tests of the run lifecycle. It keeps what it was asked to
/// create, so a test can look at it.
/// </summary>
public sealed class InMemoryRunStore : IRunStore
{
    private readonly List<ActiveSearch> _searches = [];

    private readonly List<NewRun> _created = [];



    /// <summary>The run that was started last, or <see langword="null"/> when there is none.</summary>
    public RunState? LastRun { get; set; }



    /// <summary>Every run the store was asked to create, the first one first.</summary>
    public IReadOnlyList<NewRun> Created => _created;



    /// <summary>
    /// Adds an active search. Searches are read in the order they were added.
    /// </summary>
    /// <param name="search">The search.</param>
    public void Hold(ActiveSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);

        _searches.Add(search);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<ActiveSearch>> ReadActiveSearchesAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<ActiveSearch> held = [.. _searches];

        return Task.FromResult(held);
    }



    /// <inheritdoc />
    public Task<RunState?> ReadLastRunAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(LastRun);
    }



    /// <inheritdoc />
    /// <remarks>The new run becomes the last run, in progress and holding no lease.</remarks>
    public Task<Guid> CreateAsync(NewRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        cancellationToken.ThrowIfCancellationRequested();

        var id = Guid.NewGuid();

        _created.Add(run);
        LastRun = new RunState(id, RunStatus.InProgress, LatestLeaseExpiresUtc: null);

        return Task.FromResult(id);
    }
}
