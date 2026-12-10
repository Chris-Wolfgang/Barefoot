using Wolfgang.Barefoot.Contracts.Runs;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Reads the run in flight, as the Admin's Runs page shows it
/// (DESIGN §12; <see cref="IRunMonitorService"/>).
/// </summary>
/// <remarks>
/// The store counts the work and decides nothing else.
/// </remarks>
public interface IRunMonitorStore
{
    /// <summary>
    /// The run in progress with its work counted, or <see langword="null"/> when there is none.
    /// The searches it covers come first by run order, highest first, then in the order they were
    /// created; the searches it left out are not listed.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<RunProgressResponse?> ReadCurrentAsync(CancellationToken cancellationToken);
}
