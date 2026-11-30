namespace Wolfgang.Barefoot.Core.Runs;

/// <summary>
/// One search's part in a run that is being created (<see cref="NewRun"/>).
/// </summary>
/// <param name="SearchId">The search.</param>
/// <param name="FirstCheckIn">The first check-in date its window stands for.</param>
/// <param name="LastCheckIn">The last check-in date its window stands for.</param>
/// <param name="SkipReason">
/// Why the run leaves the search out, or <see langword="null"/> when the search is run. A search
/// that is left out has no lookups.
/// </param>
public sealed record NewRunSearch
(
    Guid SearchId,
    DateOnly FirstCheckIn,
    DateOnly LastCheckIn,
    string? SkipReason
);
