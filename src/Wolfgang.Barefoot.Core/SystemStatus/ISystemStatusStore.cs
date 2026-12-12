namespace Wolfgang.Barefoot.Core.SystemStatus;

/// <summary>
/// Counts what the System dashboard shows from the database (DESIGN §12; Barefoot#115).
/// </summary>
public interface ISystemStatusStore
{
    /// <summary>
    /// The dashboard's counts, the digests counted from the instant given.
    /// </summary>
    /// <param name="monthStartUtc">When the month began: digests before it are not counted.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<DashboardCounts> ReadCountsAsync(DateTimeOffset monthStartUtc, CancellationToken cancellationToken);
}
