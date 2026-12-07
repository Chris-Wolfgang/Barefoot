using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// The strip above the results grid: what one run found for one search, in a few numbers
/// (DESIGN §12, Results).
/// </summary>
public static class ResultSummary
{
    /// <summary>
    /// The summary of a run.
    /// </summary>
    /// <param name="rows">Every room option the run found for the search, matching the digest filters or not.</param>
    /// <param name="previous">The run before it, or <see langword="null"/> when there is none.</param>
    /// <param name="offlineResorts">
    /// The short names of the search's resorts that were offline and were not looked up.
    /// </param>
    /// <returns>
    /// The counts; the cheapest room price and the cheapest total among the matches; the change of
    /// that total against the previous run's, when both runs have one; and the offline resorts by
    /// name. Of matches with the same total, the cheapest is the first by resort name, then by
    /// check-in.
    /// </returns>
    public static ResultSummaryResponse Of
    (
        IReadOnlyCollection<ResultRowResponse> rows,
        PreviousRun? previous,
        IEnumerable<string> offlineResorts
    )
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(offlineResorts);

        var matches = rows
            .Where(row => row.MatchesFilters)
            .ToList();

        var cheapest = matches
            .OrderBy(row => row.TotalAmount)
            .ThenBy(row => row.ResortName, StringComparer.Ordinal)
            .ThenBy(row => row.CheckIn)
            .FirstOrDefault();

        return new ResultSummaryResponse
        (
            matches.Count,
            rows.Count,
            matches.Count == 0 ? null : matches.Min(row => row.RoomAmount),
            cheapest is null ? null : CheapestOf(cheapest),
            cheapest?.TotalAmount - previous?.CheapestTotalAmount,
            previous?.CapturedUtc,
            offlineResorts
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList()
        );
    }



    private static CheapestTotalResponse CheapestOf(ResultRowResponse row)
    {
        return new CheapestTotalResponse
        (
            row.TotalAmount,
            row.ResortName,
            row.CheckIn,
            ResultTotal.Of(row.RoomAmount, row.Flights).AirportCode
        );
    }
}
