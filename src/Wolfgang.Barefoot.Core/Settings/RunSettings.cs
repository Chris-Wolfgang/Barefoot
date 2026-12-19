using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Extensions.IComparable;

namespace Wolfgang.Barefoot.Core.Settings;

/// <summary>
/// The settings a run reads when it starts (ADR 0011 §9 to §11).
/// </summary>
public static class RunSettings
{
    /// <summary>
    /// The most days ahead the earliest check-in may be set to: a year. A larger number, such as a
    /// typing mistake, would leave every search with no check-in date to look up.
    /// </summary>
    public const int MaxLeadDays = 365;



    /// <summary>
    /// How many days ahead the earliest check-in of a run is. The API applies it when it resolves
    /// check-in windows; it never reaches the worker.
    /// </summary>
    public static readonly SettingKey<int> MinLeadDays = new
    (
        "run.min_lead_days",
        4,
        "How many days ahead of the day of a run the earliest check-in is.",
        value => value.IsInRange(0, MaxLeadDays) ? null : "The lead time is between 0 and 365 days."
    );



    /// <summary>
    /// How long a worker holds a claimed lookup, in seconds. The API sets every lease; a worker
    /// does not choose it.
    /// </summary>
    public static readonly SettingKey<int> LeaseSeconds = new
    (
        "run.lease_seconds",
        300,
        "How long a worker holds a lookup it claimed before the lookup returns to the others, in seconds.",
        value => value >= 60 ? null : "A lease lasts at least 60 seconds."
    );



    /// <summary>The pause a worker makes between two lookups, in milliseconds.</summary>
    public static readonly SettingKey<int> PolitenessDelayMs = new
    (
        "run.politeness_delay_ms",
        2500,
        "The pause between two lookups against the booking site, in milliseconds.",
        value => value >= 1000 ? null : "The pause between two lookups is at least 1000 milliseconds."
    );



    /// <summary>The most a worker adds to the pause at random, in milliseconds.</summary>
    public static readonly SettingKey<int> PolitenessJitterMs = new
    (
        "run.politeness_jitter_ms",
        750,
        "The most that is added at random to the pause between two lookups, in milliseconds.",
        value => value >= 0 ? null : "The random part of the pause cannot be below 0 milliseconds."
    );



    /// <summary>The most runs <see cref="SecondsPerLookupRuns"/> may name.</summary>
    public const int MaxSecondsPerLookupRuns = 100;



    /// <summary>
    /// How many of the latest timed runs the search cost preview averages the time of one lookup
    /// over (Barefoot#812). A run is timed when it is over, has a finish and did some work.
    /// </summary>
    public static readonly SettingKey<int> SecondsPerLookupRuns = new
    (
        "run.seconds_per_lookup_runs",
        5,
        "How many of the latest runs the time of one lookup is averaged over, for the cost a search adds to a run.",
        value => value.IsInRange(1, MaxSecondsPerLookupRuns) ? null : "The time of one lookup is averaged over 1 to 100 runs."
    );



    /// <summary>
    /// How many searches one person may have Active at a time (ADR 0005). Activating one more is
    /// refused.
    /// </summary>
    public static readonly SettingKey<int> MaxActiveSearchesPerUser = new
    (
        "run.max_active_searches_per_user",
        5,
        "How many searches one person may have active at a time.",
        value => value >= 1 ? null : "A person may have at least 1 active search."
    );
}
