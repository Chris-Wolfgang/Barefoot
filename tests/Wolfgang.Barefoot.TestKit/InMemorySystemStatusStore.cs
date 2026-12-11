using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The System dashboard's counts, held in memory, for tests of what reads them. It records the
/// instant the month was said to begin.
/// </summary>
public sealed class InMemorySystemStatusStore : ISystemStatusStore
{
    /// <summary>The counts it answers.</summary>
    public DashboardCounts Counts { get; set; } = new
    (
        MonthSentDigestCount: 0,
        MonthFailedDigestCount: 0,
        UserCount: 0,
        ActiveUserCount: 0,
        ActiveSearchCount: 0,
        AirportsWithoutTimeZoneCount: 0
    );



    /// <summary>The instant the counts were last asked from, or <see langword="null"/> when they never were.</summary>
    public DateTimeOffset? LastMonthStartUtc { get; private set; }



    /// <inheritdoc />
    public Task<DashboardCounts> ReadCountsAsync(DateTimeOffset monthStartUtc, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        LastMonthStartUtc = monthStartUtc;

        return Task.FromResult(Counts);
    }
}
