using Wolfgang.Barefoot.Contracts.Dashboard;

namespace Wolfgang.Barefoot.Contracts.Searches;

/// <summary>
/// The latest run a search took part in, as a row of the searches list shows it: the date, the
/// outcome pill, the cheapest total and the change since the run before (DESIGN §4; Barefoot#73).
/// It is read as a row of the Dashboard's Recent results is (<see cref="RecentResultResponse"/>).
/// </summary>
/// <param name="SearchRunId">
/// The id of the search's part of the run, which the Results screen takes, or <see langword="null"/>
/// when the run left the search out.
/// </param>
/// <param name="StartedUtc">When the run started.</param>
/// <param name="Status">How the search fared on the run.</param>
/// <param name="CheapestTotalAmount">
/// The lowest total of a match on the run, or <see langword="null"/> when nothing matched, the run
/// left the search out, or what it found cannot be read.
/// </param>
/// <param name="ChangeAmount">
/// The cheapest total less the run before's cheapest total: negative is cheaper. It is
/// <see langword="null"/> while the run is in progress, or when there is no run before to compare with.
/// </param>
public sealed record SearchLastRunResponse
(
    Guid? SearchRunId,
    DateTimeOffset StartedUtc,
    RecentResultStatus Status,
    decimal? CheapestTotalAmount,
    decimal? ChangeAmount
);
