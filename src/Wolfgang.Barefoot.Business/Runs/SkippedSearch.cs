using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Business.Runs;

/// <summary>
/// An active search a run leaves out. It has no lookups.
/// </summary>
/// <param name="SearchId">The search.</param>
/// <param name="Kind">Why it is left out.</param>
/// <param name="Window">
/// The check-in dates the window resolved to on the day, or the dates of the window that has passed.
/// </param>
public sealed record SkippedSearch(Guid SearchId, SkipKind Kind, ResolvedWindow Window);
