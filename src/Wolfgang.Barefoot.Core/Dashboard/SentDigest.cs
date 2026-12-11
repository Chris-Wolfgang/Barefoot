namespace Wolfgang.Barefoot.Core.Dashboard;

/// <summary>
/// A digest that was sent to a person (<see cref="IDashboardStore.ReadLatestDigestAsync"/>).
/// </summary>
/// <param name="DigestId">The digest's id.</param>
/// <param name="SearchRunId">The id of the search's part of the run the digest reports on.</param>
/// <param name="SentUtc">When it was sent.</param>
public sealed record SentDigest
(
    Guid DigestId,
    Guid SearchRunId,
    DateTimeOffset SentUtc
);
