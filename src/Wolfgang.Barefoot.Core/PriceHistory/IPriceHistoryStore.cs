using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// Reads what the price history is built from (DESIGN §12, Price history): a search's stay and
/// occupancy, the rooms it captured, and how one room on one check-in date was priced, run after run.
/// </summary>
public interface IPriceHistoryStore
{
    /// <summary>
    /// The stay, occupancy, cabin and resorts of one search.
    /// </summary>
    /// <param name="searchId">The search's id.</param>
    /// <param name="visibility">Whose searches may be seen.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns><see langword="null"/> when there is no such search, or it is not seen.</returns>
    Task<PriceHistorySearch?> ReadSearchAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Every room one search found at one resort, with the check-in date it was found for: what the
    /// price history's pickers offer.
    /// </summary>
    /// <param name="searchId">The search's id.</param>
    /// <param name="resortId">The resort's id.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The rooms, in no particular order, repeats included.</returns>
    Task<IReadOnlyList<StoredRoom>> ReadRoomsAsync
    (
        Guid searchId,
        Guid resortId,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// What every finished lookup of one stay read for one room: one price per run.
    /// </summary>
    /// <param name="lookup">The stay, the room, the airfare and whose captures.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// One price per lookup that is not pending, oldest first. A lookup that failed, or did not
    /// offer the room, is a price with no room amount.
    /// </returns>
    Task<IReadOnlyList<StoredPrice>> ReadPricesAsync(PriceLookup lookup, CancellationToken cancellationToken);
}
