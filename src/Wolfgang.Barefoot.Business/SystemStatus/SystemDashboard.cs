using System.Globalization;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Runs;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Business.SystemStatus;

/// <summary>
/// The Admin's System dashboard: the last run, the budget and what needs attention (DESIGN §12;
/// Barefoot#115).
/// </summary>
/// <remarks>
/// The budget's figures come from the hosting platform, which the API may not read yet (DESIGN §12,
/// Budget and health), so every one is unknown. The month is the calendar month in UTC.
/// </remarks>
public sealed class SystemDashboard
{
    /// <summary>The budget while the hosting platform's figures cannot be read: every figure unknown.</summary>
    internal static readonly BudgetResponse UnknownBudget = new
    (
        DatabaseStatus.NotSet,
        DatabaseAllowanceUsedPercent: null,
        DatabaseAllowanceResetsOn: null,
        StorageUsedBytes: null,
        StorageLimitBytes: null,
        ComputeUsedPercent: null,
        ComputeAsOfUtc: null
    );

    private readonly IRunMonitorService _runs;

    private readonly IRunMonitorStore _workers;

    private readonly ISystemStatusStore _store;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Creates the dashboard.
    /// </summary>
    /// <param name="runs">Reads the history of runs.</param>
    /// <param name="workers">Reads the worker last seen.</param>
    /// <param name="store">Counts the rest.</param>
    /// <param name="clock">Says when the month began.</param>
    public SystemDashboard(IRunMonitorService runs, IRunMonitorStore workers, ISystemStatusStore store, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentNullException.ThrowIfNull(workers);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);

        _runs = runs;
        _workers = workers;
        _store = store;
        _clock = clock;
    }



    /// <summary>
    /// The last run, the budget, this month's digests, the worker last seen, the people and their
    /// searches, and what needs attention, the most pressing first.
    /// </summary>
    /// <param name="cancellationToken">Stops the call.</param>
    public async Task<SystemDashboardResponse> GetAsync(CancellationToken cancellationToken)
    {
        var history = await _runs
            .ListHistoryAsync(new PageRequest(Size: 1), cancellationToken)
            .ConfigureAwait(false);
        var lastRun = history.Items.Count == 0 ? null : history.Items[0];

        var worker = await _workers
            .ReadLastWorkerAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = _clock.GetUtcNow();
        var counts = await _store
            .ReadCountsAsync(new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero), cancellationToken)
            .ConfigureAwait(false);

        return new SystemDashboardResponse
        (
            lastRun,
            UnknownBudget,
            counts.MonthSentDigestCount,
            counts.MonthFailedDigestCount,
            worker?.Name,
            worker?.LastSeenUtc,
            counts.UserCount,
            counts.ActiveUserCount,
            counts.ActiveSearchCount,
            NeedsAttention(lastRun, counts)
        );
    }



    /// <summary>
    /// What the Admin should look at, the most pressing first: a last run that did not finish, then
    /// digests that could not be delivered, then airports without a time zone.
    /// </summary>
    internal static IReadOnlyList<AttentionItemResponse> NeedsAttention(RunHistoryResponse? lastRun, DashboardCounts counts)
    {
        var items = new List<AttentionItemResponse>();

        if (lastRun is { Status: RunStatus.Incomplete or RunStatus.Failed })
        {
            items.Add
            (
                new AttentionItemResponse
                (
                    "The last run did not finish",
                    lastRun.Note ?? $"It ended {lastRun.Status}.",
                    AttentionTarget.Runs
                )
            );
        }

        if (counts.MonthFailedDigestCount > 0)
        {
            items.Add
            (
                new AttentionItemResponse
                (
                    "Digests could not be delivered",
                    string.Format(CultureInfo.InvariantCulture, "{0} this month.", counts.MonthFailedDigestCount),
                    AttentionTarget.Deliveries
                )
            );
        }

        if (counts.AirportsWithoutTimeZoneCount > 0)
        {
            items.Add
            (
                new AttentionItemResponse
                (
                    "Airports without a time zone",
                    string.Format(CultureInfo.InvariantCulture, "{0} airports have none yet.", counts.AirportsWithoutTimeZoneCount),
                    AttentionTarget.ReferenceData
                )
            );
        }

        return items;
    }
}
