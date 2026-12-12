using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// Which prices <see cref="IPriceHistoryStore.ReadPricesAsync"/> reads: one room of one resort for
/// one stay and occupancy (DESIGN §7: the identity of a price over time is resort, check-in date and
/// room category).
/// </summary>
/// <param name="ResortId">The resort.</param>
/// <param name="RoomCategoryId">The room category.</param>
/// <param name="CheckIn">The check-in date.</param>
/// <param name="CheckOut">The check-out date.</param>
/// <param name="AdultCount">The number of adults.</param>
/// <param name="ChildCount">The number of children.</param>
/// <param name="InfantCount">The number of infants.</param>
public sealed record PriceLookup
(
    Guid ResortId,
    Guid RoomCategoryId,
    DateOnly CheckIn,
    DateOnly CheckOut,
    int AdultCount,
    int ChildCount,
    int InfantCount
)
{
    /// <summary>
    /// The departure airport the cheapest airfare is read from, or <see langword="null"/> for the
    /// room alone.
    /// </summary>
    public Guid? DepartureAirportId { get; init; }



    /// <summary>The cabin the airfare is in, or <see langword="null"/> for any cabin.</summary>
    public Cabin? Cabin { get; init; }



    /// <summary>
    /// Only lookups one of this owner's searches asked for, or <see langword="null"/> for the
    /// lookups of every owner.
    /// </summary>
    public Guid? OwnerId { get; init; }



    /// <summary>Only prices read at or after this instant, or <see langword="null"/> for every price.</summary>
    public DateTimeOffset? FromUtc { get; init; }
}
