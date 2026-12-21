using System.Text.Json.Serialization;

namespace Wolfgang.Barefoot.Contracts.Searches;

/// <summary>
/// A stored search, as the API returns it.
/// </summary>
/// <param name="Id">The search's id, minted by the API (ADR 0012 §4).</param>
/// <param name="OwnerId">The user the search belongs to.</param>
/// <param name="Status">Where the search is in its life.</param>
/// <param name="Version">
/// The row version. It is the search's ETag: a change or a delete must name the version it was read
/// at (ADR 0012 §3).
/// </param>
/// <param name="Definition">What the search looks for and what its digest shows.</param>
public sealed record SearchResponse
(
    Guid Id,
    Guid OwnerId,
    SearchStatus Status,
    long Version,
    SearchDefinition Definition
)
{
    /// <summary>
    /// The latest run the search took part in. Only the list of searches fills it (Barefoot#73); it is
    /// left out of the list for a search that never ran, and out of every other response.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SearchLastRunResponse? LastRun { get; init; }



    /// <summary>
    /// The resorts the search looks up, by the names lists use, in the order of the definition's
    /// <c>resortIds</c>. Only the list of searches fills it (Barefoot#73); it
    /// is left out of every other response.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SearchResortResponse>? Resorts { get; init; }



    /// <summary>
    /// The codes of the departure airports, in the order of the definition's
    /// <c>departureAirportIds</c>: none when flights are off. Only the list of
    /// searches fills it (Barefoot#73); it is left out of every other response.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? DepartureAirportCodes { get; init; }
}
