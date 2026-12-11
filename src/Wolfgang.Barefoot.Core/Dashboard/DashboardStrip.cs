namespace Wolfgang.Barefoot.Core.Dashboard;

/// <summary>
/// What the Dashboard's status strip is built from, as stored (<see cref="IDashboardStore.ReadStripAsync"/>).
/// </summary>
/// <param name="ActiveSearchCount">How many of the person's searches are active.</param>
/// <param name="LastSearchedUtc">
/// When the latest run that looked up one of the person's searches started, or <see langword="null"/>
/// when none has. A run that left every one of their searches out does not count.
/// </param>
/// <param name="LastDigestUtc">When a digest was last sent to the person, or <see langword="null"/>.</param>
public sealed record DashboardStrip
(
    int ActiveSearchCount,
    DateTimeOffset? LastSearchedUtc,
    DateTimeOffset? LastDigestUtc
);
