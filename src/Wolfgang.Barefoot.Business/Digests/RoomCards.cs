using Wolfgang.Barefoot.Core.Digests;

namespace Wolfgang.Barefoot.Business.Digests;

/// <summary>
/// The room cards a digest shows: every room a run found for a search that passes the search's
/// digest filters, priced with the cheapest airfare when the search includes flights
/// (DESIGN §4 and §9).
/// </summary>
public static class RoomCards
{
    /// <summary>
    /// The cards per resort, in no particular order. A resort with no card is not in the result.
    /// </summary>
    /// <remarks>
    /// A room is left out when the site shows it sold out or gave no price, when it does not pass
    /// the room filters, when its total is over the search's limit, or when round trips were found
    /// for its stay and none of them passes the limits on stops and flight time. A room whose stay
    /// has no round trip at all is shown at the room's price alone.
    /// </remarks>
    /// <param name="search">The search as the run took it.</param>
    /// <param name="rooms">Every room the run found for the search.</param>
    /// <param name="fares">Every round trip the run found for the search's stays.</param>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<DigestRoom>> Of
    (
        DigestSearch search,
        IReadOnlyList<FoundRoom> rooms,
        IReadOnlyList<FoundFare> fares
    )
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(fares);

        var filter = FilterOf(search);
        var driveMinutes = search.Resorts.ToDictionary(resort => resort.Id, resort => resort.DriveMinutes);
        var faresByStay = fares.ToLookup(fare => fare.SearchItemId);
        var cards = new Dictionary<Guid, List<DigestRoom>>();

        foreach (var room in rooms)
        {
            var facts = FactsOf(room, driveMinutes.GetValueOrDefault(room.ResortId));

            if (!RoomMatch.Matches(facts, filter) || CardOf(room, search, faresByStay[room.SearchItemId]) is not { } card)
            {
                continue;
            }

            if (!cards.TryGetValue(room.ResortId, out var ofResort))
            {
                ofResort = [];
                cards[room.ResortId] = ofResort;
            }

            ofResort.Add(card);
        }

        return cards.ToDictionary(resort => resort.Key, resort => (IReadOnlyList<DigestRoom>)resort.Value);
    }



    /// <summary>
    /// Whether a digest of the search shows a room, by the rules of <see cref="Of"/>.
    /// </summary>
    /// <param name="search">The search as the run took it.</param>
    /// <param name="room">A room the run found for the search.</param>
    /// <param name="faresOfStay">Every round trip the run found for the room's stay.</param>
    public static bool Shows(DigestSearch search, FoundRoom room, IEnumerable<FoundFare> faresOfStay)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(faresOfStay);

        var driveMinutes = search
            .Resorts
            .FirstOrDefault(resort => resort.Id == room.ResortId)
            ?.DriveMinutes;

        return RoomMatch.Matches(FactsOf(room, driveMinutes), FilterOf(search))
            && CardOf(room, search, faresOfStay) is not null;
    }



    /// <summary>
    /// What the room filters look at in a room.
    /// </summary>
    private static RoomFacts FactsOf(FoundRoom room, int? driveMinutes)
    {
        return new RoomFacts
        (
            room.Level?.Id,
            room.View?.Id,
            room.Type?.Id,
            room.Features
                .Select(feature => feature.Id)
                .ToHashSet(),
            driveMinutes
        );
    }



    /// <summary>
    /// The card of a room that passed the room filters, or <see langword="null"/> when its price
    /// or its flights keep it out of the digest.
    /// </summary>
    private static DigestRoom? CardOf(FoundRoom room, DigestSearch search, IEnumerable<FoundFare> faresOfStay)
    {
        if (room.IsSoldOut || room.TotalAmount is not { } roomAmount)
        {
            return null;
        }

        var found = faresOfStay.ToList();
        var prices = CheapestFares.PerAirport(FareOptions.Of(found, search.MaxFlightMinutes), search.MaxStopCount);

        if (found.Count > 0 && prices.Count == 0)
        {
            return null;
        }

        var total = RoomTotal.Of(roomAmount, prices);

        if (!total.IsWithin(search.MaxTotalAmount))
        {
            return null;
        }

        return new DigestRoom
        (
            total.Amount,
            total.Note,
            room.RoomName,
            RoomAmenities.Of
            (
                room.Level?.Name,
                room.View?.Name,
                room.Type?.Name,
                room.Features.Select(feature => feature.Name)
            ),
            room.CheckIn,
            room.CheckOut.DayNumber - room.CheckIn.DayNumber,
            roomAmount,
            room.RegularAmount,
            room.Promotion,
            prices
        );
    }



    /// <summary>
    /// The room filters of a search, by vocabulary value.
    /// </summary>
    private static RoomFilter FilterOf(DigestSearch search)
    {
        return new RoomFilter
        {
            LevelIds = IdsOf(search.Levels),
            ViewIds = IdsOf(search.Views),
            TypeIds = IdsOf(search.Types),
            RequiredFeatureIds = IdsOf(search.RequiredFeatures),
            MaxDriveMinutes = search.MaxDriveMinutes,
        };
    }



    private static HashSet<Guid> IdsOf(IReadOnlyList<NamedValue> values)
    {
        return values
            .Select(value => value.Id)
            .ToHashSet();
    }
}
