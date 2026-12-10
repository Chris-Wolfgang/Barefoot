using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Contracts.Results;
using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Results;

/// <summary>
/// The rows of the results grid: every room option a run found for a search, priced, compared with
/// the previous run and marked as passing the digest filters or not (DESIGN §12, Results).
/// </summary>
public static class ResultRows
{
    /// <summary>
    /// The rows of a run, in no particular order.
    /// </summary>
    /// <remarks>
    /// A room the site shows sold out or gave no price for has no row: there is no price to show.
    /// A room passes the digest filters when a digest of the search would show it
    /// (<see cref="RoomCards.Shows"/>).
    /// </remarks>
    /// <param name="search">The search as the run took it.</param>
    /// <param name="rooms">Every room the run found for the search.</param>
    /// <param name="fares">Every round trip the run found for the search's stays.</param>
    /// <param name="previous">The totals of the run the rows are compared with.</param>
    public static IReadOnlyList<ResultRowResponse> Of
    (
        DigestSearch search,
        IReadOnlyList<FoundRoom> rooms,
        IReadOnlyList<FoundFare> fares,
        PreviousTotals previous
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(fares);
        ArgumentNullException.ThrowIfNull(previous);

        var names = search.Resorts.ToDictionary(resort => resort.Id, NameOf);
        var faresByStay = fares.ToLookup(fare => fare.SearchItemId);
        var rows = new List<ResultRowResponse>();

        foreach (var room in rooms)
        {
            if (room.IsSoldOut || room.TotalAmount is not { } roomAmount)
            {
                continue;
            }

            var faresOfStay = faresByStay[room.SearchItemId].ToList();
            var flights = FlightsOf(faresOfStay);
            var total = ResultTotal.Of(roomAmount, flights);
            var change = previous.ChangeOf(new RoomKey(room.ResortId, room.RoomCategoryCode, room.CheckIn), total.Amount);

            rows.Add
            (
                new ResultRowResponse
                (
                    room.RoomResultId,
                    room.ResortId,
                    names.GetValueOrDefault(room.ResortId, ""),
                    room.CheckIn,
                    room.CheckOut.DayNumber - room.CheckIn.DayNumber,
                    room.RoomCategoryCode,
                    room.RoomName,
                    room.Level?.Name,
                    room.View?.Name,
                    roomAmount,
                    room.RegularAmount,
                    room.Promotion,
                    flights,
                    total.Amount,
                    change.Amount,
                    change.IsNew,
                    RoomCards.Shows(search, room, faresOfStay)
                )
            );
        }

        return rows;
    }



    /// <summary>
    /// The totals of a run's rows, for comparing a later run with it.
    /// </summary>
    /// <param name="rows">The rows of the run, as <see cref="Of"/> gave them.</param>
    public static PreviousTotals TotalsOf(IEnumerable<ResultRowResponse> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        return PreviousTotals.Of
        (
            rows.Select
            (
                row => KeyValuePair.Create(new RoomKey(row.ResortId, row.RoomCategoryCode, row.CheckIn), row.TotalAmount)
            )
        );
    }



    /// <summary>
    /// The resort's name as the grid shows it: the short one when it has one.
    /// </summary>
    /// <param name="resort">The resort.</param>
    public static string NameOf(DigestSearchResort resort)
    {
        ArgumentNullException.ThrowIfNull(resort);

        return string.IsNullOrWhiteSpace(resort.ShortName)
            ? resort.Name
            : resort.ShortName;
    }



    /// <summary>
    /// One airport button per flight set of the stay that has round trips.
    /// </summary>
    private static IReadOnlyList<ResultFlightsResponse> FlightsOf(List<FoundFare> faresOfStay)
    {
        return FlightRange.InOrder
        (
            faresOfStay
                .GroupBy(fare => (fare.FlightSetId, fare.OriginAirportCode))
                .Select
                (
                    set => FlightRange.Of
                    (
                        set.Key.FlightSetId,
                        set.Key.OriginAirportCode,
                        set
                            .Select(fare => fare.FareAmount)
                            .ToList()
                    )
                )
        );
    }
}
