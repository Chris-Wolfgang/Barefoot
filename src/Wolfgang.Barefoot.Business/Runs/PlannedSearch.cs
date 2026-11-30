using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// A search a run covers.
/// </summary>
/// <param name="SearchId">The search.</param>
/// <param name="Window">The check-in dates its window resolved to on the day.</param>
/// <param name="OfflineResortIds">
/// The resorts of the search the booking site does not list on the day. They are not looked up.
/// </param>
public sealed record PlannedSearch
(
    Guid SearchId,
    ResolvedWindow Window,
    IReadOnlyList<Guid> OfflineResortIds
);
