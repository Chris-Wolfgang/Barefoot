namespace Wolfgang.Barefoot.Core.SystemStatus;

/// <summary>
/// The figures of the System dashboard that are counted in the database (DESIGN §12, Budget and
/// health: the table-backed cards).
/// </summary>
/// <param name="MonthSentDigestCount">How many digests were sent since the month began.</param>
/// <param name="MonthFailedDigestCount">How many digests stored since the month began could not be delivered.</param>
/// <param name="UserCount">How many people have signed in at least once.</param>
/// <param name="ActiveUserCount">How many of them own an active search.</param>
/// <param name="ActiveSearchCount">How many searches are active, over everyone.</param>
/// <param name="AirportsWithoutTimeZoneCount">How many airports have no time zone yet.</param>
public sealed record DashboardCounts
(
    int MonthSentDigestCount,
    int MonthFailedDigestCount,
    int UserCount,
    int ActiveUserCount,
    int ActiveSearchCount,
    int AirportsWithoutTimeZoneCount
);
