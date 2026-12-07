using System.Runtime.InteropServices;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// What the summary of a run needs to know of the run before it (<see cref="ResultSummary"/>).
/// </summary>
/// <param name="CapturedUtc">The instant the run picker shows for the previous run.</param>
/// <param name="CheapestTotalAmount">
/// The lowest total among the previous run's matches, or <see langword="null"/> when nothing matched.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PreviousRun(DateTimeOffset CapturedUtc, decimal? CheapestTotalAmount);
