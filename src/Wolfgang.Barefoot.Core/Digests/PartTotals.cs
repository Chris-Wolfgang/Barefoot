namespace Wolfgang.Barefoot.Core.Digests;

/// <summary>
/// The totals of a search's part of a run, worked out when the search is completed for the run, so
/// that the searches list and the Dashboard read them without reading what the run found
/// (Barefoot#828).
/// </summary>
/// <param name="CheapestTotalAmount">
/// The cheapest total among the rooms that pass the search's digest filters, or
/// <see langword="null"/> when none does.
/// </param>
/// <param name="ChangeAmount">
/// How much that total changed against the run before, or <see langword="null"/> when either run
/// has no cheapest total or there is no run before.
/// </param>
/// <param name="SearchVersion">The search's <c>Version</c> the totals were worked out under.</param>
public sealed record PartTotals(decimal? CheapestTotalAmount, decimal? ChangeAmount, long SearchVersion);
