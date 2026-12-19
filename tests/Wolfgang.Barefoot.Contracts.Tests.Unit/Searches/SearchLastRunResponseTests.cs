using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Dashboard;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit.Searches;

/// <summary>
/// A search on the searches list carries its last run; a search that never ran, and a search read on
/// its own, carry none (Barefoot#73).
/// </summary>
public sealed class SearchLastRunResponseTests
{
    private static readonly Guid Id = Guid.Parse("3f2a1b0c-9d8e-4f7a-b6c5-d4e3f2a1b0c9");

    private static readonly Guid Owner = Guid.Parse("a9b8c7d6-e5f4-4a3b-9c2d-1e0f9a8b7c6d");

    private static readonly Guid Part = Guid.Parse("51000000-0000-4000-8000-000000000002");

    private static readonly DateTimeOffset Started = new(2026, 11, 4, 6, 0, 0, TimeSpan.Zero);

    private static readonly SearchDefinition Definition = new()
    {
        Name = "Anniversary",
        Brand = Brand.Sandals,
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.Recurring,
    };



    [Fact]
    public void Serialize_when_the_search_has_no_last_run_leaves_the_member_out()
    {
        var json = JsonSerializer.Serialize(new SearchResponse(Id, Owner, SearchStatus.Draft, 1, Definition), ContractsJson.Default.SearchResponse);

        Assert.DoesNotContain("lastRun", json, StringComparison.Ordinal);
    }



    [Fact]
    public void Serialize_when_the_search_has_a_last_run_writes_it_and_reads_it_back()
    {
        var search = new SearchResponse(Id, Owner, SearchStatus.Active, 4, Definition)
        {
            LastRun = new SearchLastRunResponse(Part, Started, RecentResultStatus.Complete, 4800m, -100m),
        };

        var json = JsonSerializer.Serialize(search, ContractsJson.Default.SearchResponse);

        Assert.Contains
        (
            $$"""
            "lastRun":{"searchRunId":"{{Part}}","startedUtc":"2026-11-04T06:00:00+00:00","status":"Complete","cheapestTotalAmount":4800,"changeAmount":-100}
            """,
            json,
            StringComparison.Ordinal
        );
        Assert.Equal(search.LastRun, JsonSerializer.Deserialize(json, ContractsJson.Default.SearchResponse)?.LastRun);
    }



    [Fact]
    public void Constructor_when_the_run_left_the_search_out_keeps_no_part_and_no_totals()
    {
        var run = new SearchLastRunResponse(SearchRunId: null, Started, RecentResultStatus.Skipped, CheapestTotalAmount: null, ChangeAmount: null);

        Assert.Equal((null, Started, RecentResultStatus.Skipped, null, null), (run.SearchRunId, run.StartedUtc, run.Status, run.CheapestTotalAmount, run.ChangeAmount));
    }
}
