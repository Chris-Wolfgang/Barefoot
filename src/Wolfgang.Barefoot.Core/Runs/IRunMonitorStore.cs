using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// Reads the run in flight and the runs that are over, as the Admin's Runs page shows them
/// (DESIGN §12; <see cref="IRunMonitorService"/>).
/// </summary>
/// <remarks>
/// The store counts the work and decides nothing else. How long a past run took is worked out by the caller.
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



    /// <summary>
    /// One page of the runs that are not in progress, ordered by when they were created.
    /// </summary>
    /// <param name="query">
    /// Which page. Its cursor, if any, holds a sort value <see cref="RunLists.TryReadSortValue"/> can read.
    /// </param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<PastRun>> ListHistoryAsync(PageQuery query, CancellationToken cancellationToken);



    /// <summary>
    /// The worker that last claimed work in any run, or <see langword="null"/> when none ever has.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<LastWorker?> ReadLastWorkerAsync(CancellationToken cancellationToken);
}
