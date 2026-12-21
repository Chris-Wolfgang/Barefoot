using System.Text.Json;
using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Contracts.Tests.Unit.Searches;

/// <summary>
/// A search on the searches list carries the names of its resorts and the codes of its departure
/// airports; a search read on its own carries neither (Barefoot#73).
/// </summary>
public sealed class SearchRowNamesTests
{
    private static readonly SearchResponse Search = new
    (
        Guid.Parse("3f2a1b0c-9d8e-4f7a-b6c5-d4e3f2a1b0c9"),
        Guid.Parse("a9b8c7d6-e5f4-4a3b-9c2d-1e0f9a8b7c6d"),
        SearchStatus.Draft,
        1,
        new SearchDefinition { Name = "Anniversary", Brand = Brand.Sandals, NightCount = 7, AdultCount = 2, WindowKind = WindowKind.Recurring }
    );



    [Fact]
    public void Serialize_when_the_search_has_no_names_leaves_both_members_out()
    {
        var json = JsonSerializer.Serialize(Search, ContractsJson.Default.SearchResponse);

        Assert.DoesNotContain("\"resorts\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("departureAirportCodes", json, StringComparison.Ordinal);
    }



    [Fact]
    public void Serialize_when_the_search_has_names_writes_them_and_reads_them_back()
    {
        var search = Search with
        {
            Resorts = [new SearchResortResponse("Alpha", IsOffline: true)],
            DepartureAirportCodes = ["XAA"],
        };

        var json = JsonSerializer.Serialize(search, ContractsJson.Default.SearchResponse);
        var read = JsonSerializer.Deserialize(json, ContractsJson.Default.SearchResponse);

        Assert.Contains
        (
            """
            "resorts":[{"name":"Alpha","isOffline":true}],"departureAirportCodes":["XAA"]
            """,
            json,
            StringComparison.Ordinal
        );
        Assert.Equal(search.Resorts, read?.Resorts);
        Assert.Equal(search.DepartureAirportCodes, read?.DepartureAirportCodes);
    }
}
