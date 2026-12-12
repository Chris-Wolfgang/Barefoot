using Microsoft.AspNetCore.Mvc;
using Wolfgang.Barefoot.Contracts.PriceHistory;

namespace Wolfgang.Barefoot.Api.Endpoints;

/// <summary>
/// The query string of <c>GET /searches/{searchId}/price-history</c>. The resort, room and check-in
/// date are required; a request without one is answered as malformed.
/// </summary>
/// <param name="ResortId">The resort.</param>
/// <param name="RoomCategoryId">The room category.</param>
/// <param name="CheckIn">The check-in date.</param>
/// <param name="DepartureAirportId">The departure airport of the airfare, or none for the room alone.</param>
/// <param name="From">Only captures on or after this UTC date, or none for every capture.</param>
/// <param name="Scope">Whose captures: the caller's own (the default) or, for an Admin, every user's.</param>
internal sealed record PriceHistoryParameters
(
    [FromQuery(Name = "resortId")] Guid ResortId,
    [FromQuery(Name = "roomCategoryId")] Guid RoomCategoryId,
    [FromQuery(Name = "checkIn")] DateOnly CheckIn,
    [FromQuery(Name = "departureAirportId")] Guid? DepartureAirportId = null,
    [FromQuery(Name = "from")] DateOnly? From = null,
    [FromQuery(Name = "scope")] PriceHistoryScope? Scope = null
)
{
    /// <summary>
    /// The query the service reads, for one search.
    /// </summary>
    /// <param name="searchId">The search, from the route.</param>
    public PriceHistoryQuery QueryFor(Guid searchId)
    {
        return new PriceHistoryQuery
        (
            searchId,
            ResortId,
            RoomCategoryId,
            CheckIn,
            DepartureAirportId,
            From,
            Scope ?? PriceHistoryScope.Mine
        );
    }
}
