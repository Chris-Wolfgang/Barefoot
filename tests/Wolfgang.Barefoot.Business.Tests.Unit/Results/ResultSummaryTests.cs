using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Contracts.Results;

namespace Wolfgang.Barefoot.Business.Tests.Unit.Results;

/// <summary>
/// The summary counts what a run found and what matches, names the cheapest match and compares
/// it with the previous run (DESIGN §12, Results).
/// </summary>
public sealed class ResultSummaryTests
{
    private static readonly DateTimeOffset Before = new(2026, 12, 1, 6, 30, 0, TimeSpan.Zero);

    private static readonly DateOnly Feb24 = new(2027, 2, 24);



    [Fact]
    public void Of_when_given_rows_counts_the_matches_and_everything_found()
    {
        var summary = ResultSummary.Of
        (
            [Row("Alpha", 4000m, matches: true), Row("Beta", 3000m, matches: false), Row("Gamma", 5000m, matches: true)],
            previous: null,
            []
        );

        Assert.Equal(2, summary.MatchCount);
        Assert.Equal(3, summary.FoundCount);
    }



    [Fact]
    public void Of_when_some_rows_match_takes_the_cheapest_room_and_the_cheapest_total_from_the_matches_only()
    {
        var summary = ResultSummary.Of
        (
            [
                Row("Alpha", 4000m, matches: true, fare: 900m, airport: "HHH"),
                Row("Beta", 1000m, matches: false),
                Row("Gamma", 4200m, matches: true),
            ],
            previous: null,
            []
        );

        Assert.Equal(4000m, summary.CheapestRoomAmount);
        Assert.Equal(new CheapestTotalResponse(4200m, "Gamma", Feb24, AirportCode: null), summary.CheapestTotal);
    }



    [Fact]
    public void Of_when_the_cheapest_total_has_flights_names_the_airport_of_its_cheapest_fare()
    {
        var summary = ResultSummary.Of
        (
            [Row("Alpha", 4000m, matches: true, fare: 900m, airport: "HHH")],
            previous: null,
            []
        );

        Assert.Equal(new CheapestTotalResponse(4900m, "Alpha", Feb24, "HHH"), summary.CheapestTotal);
    }



    [Fact]
    public void Of_when_two_matches_have_the_same_total_takes_the_first_by_resort_name_then_check_in()
    {
        var summary = ResultSummary.Of
        (
            [
                Row("Beta", 4000m, matches: true),
                Row("Alpha", 4000m, matches: true, checkIn: new DateOnly(2027, 3, 1)),
                Row("Alpha", 4000m, matches: true),
            ],
            previous: null,
            []
        );

        Assert.Equal(new CheapestTotalResponse(4000m, "Alpha", Feb24, AirportCode: null), summary.CheapestTotal);
    }



    [Fact]
    public void Of_when_nothing_matches_has_no_cheapest_and_no_change()
    {
        var summary = ResultSummary.Of
        (
            [Row("Alpha", 4000m, matches: false)],
            new PreviousRun(Before, 4100m),
            []
        );

        Assert.Equal(0, summary.MatchCount);
        Assert.Null(summary.CheapestRoomAmount);
        Assert.Null(summary.CheapestTotal);
        Assert.Null(summary.ChangeAmount);
        Assert.Equal(Before, summary.PreviousCapturedUtc);
    }



    [Fact]
    public void Of_when_there_is_a_previous_run_is_the_cheapest_total_less_its_cheapest_total()
    {
        var summary = ResultSummary.Of
        (
            [Row("Alpha", 4000m, matches: true)],
            new PreviousRun(Before, 4150.25m),
            []
        );

        Assert.Equal(-150.25m, summary.ChangeAmount);
        Assert.Equal(Before, summary.PreviousCapturedUtc);
    }



    [Fact]
    public void Of_when_nothing_matched_in_the_previous_run_has_no_change_but_names_the_run()
    {
        var summary = ResultSummary.Of
        (
            [Row("Alpha", 4000m, matches: true)],
            new PreviousRun(Before, CheapestTotalAmount: null),
            []
        );

        Assert.Null(summary.ChangeAmount);
        Assert.Equal(Before, summary.PreviousCapturedUtc);
    }



    [Fact]
    public void Of_when_there_is_no_previous_run_has_no_change_and_no_instant()
    {
        var summary = ResultSummary.Of([Row("Alpha", 4000m, matches: true)], previous: null, []);

        Assert.Null(summary.ChangeAmount);
        Assert.Null(summary.PreviousCapturedUtc);
    }



    [Fact]
    public void Of_when_resorts_were_offline_lists_each_once_by_name()
    {
        var summary = ResultSummary.Of([], previous: null, ["Gamma", "Alpha", "Gamma"]);

        Assert.Equal(["Alpha", "Gamma"], summary.OfflineResorts);
        Assert.Equal(0, summary.FoundCount);
    }



    [Fact]
    public void Of_when_the_rows_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("rows", () => ResultSummary.Of(null!, previous: null, []));
    }



    [Fact]
    public void Of_when_the_offline_resorts_are_null_throws()
    {
        Assert.Throws<ArgumentNullException>("offlineResorts", () => ResultSummary.Of([], previous: null, null!));
    }



    private static ResultRowResponse Row
    (
        string resortName,
        decimal roomAmount,
        bool matches,
        decimal? fare = null,
        string airport = "HHH",
        DateOnly? checkIn = null
    )
    {
        IReadOnlyList<ResultFlightsResponse> flights = fare is { } amount
            ? [new ResultFlightsResponse(Guid.NewGuid(), airport, amount, amount + 100m, OptionCount: 2)]
            : [];

        return new ResultRowResponse
        (
            Guid.NewGuid(),
            Guid.NewGuid(),
            resortName,
            checkIn ?? Feb24,
            NightCount: 7,
            RoomCategoryCode: "OV",
            RoomName: "Oceanview",
            Level: null,
            View: null,
            roomAmount,
            RegularAmount: null,
            Promotion: null,
            flights,
            roomAmount + (fare ?? 0m),
            ChangeAmount: null,
            IsNew: false,
            matches
        );
    }
}
