using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.PriceHistory;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// What a price history is built from, held in memory, for tests of the price history service. A
/// search is answered when the visibility sees its owner; rooms and prices are answered exactly as a
/// test gave them, and the last read of each is recorded.
/// </summary>
public sealed class InMemoryPriceHistoryStore : IPriceHistoryStore
{
    /// <summary>The searches <see cref="ReadSearchAsync"/> reads from, by id.</summary>
    public IDictionary<Guid, PriceHistorySearch> Searches { get; } = new Dictionary<Guid, PriceHistorySearch>();



    /// <summary>What <see cref="ReadRoomsAsync"/> answers.</summary>
    public IList<StoredRoom> Rooms { get; } = [];



    /// <summary>What <see cref="ReadPricesAsync"/> answers.</summary>
    public IList<StoredPrice> Prices { get; } = [];



    /// <summary>
    /// The search and resort the last <see cref="ReadRoomsAsync"/> was for, or <see langword="null"/>
    /// before any.
    /// </summary>
    public (Guid SearchId, Guid ResortId)? LastRoomsRead { get; private set; }



    /// <summary>The lookup the last <see cref="ReadPricesAsync"/> was given, or <see langword="null"/> before any.</summary>
    public PriceLookup? LastLookup { get; private set; }



    /// <inheritdoc />
    public Task<PriceHistorySearch?> ReadSearchAsync
    (
        Guid searchId,
        Visibility visibility,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult
        (
            Searches.TryGetValue(searchId, out var search) && visibility.Sees(search.OwnerId)
                ? search
                : null
        );
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<StoredRoom>> ReadRoomsAsync
    (
        Guid searchId,
        Guid resortId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastRoomsRead = (searchId, resortId);

        return Task.FromResult<IReadOnlyList<StoredRoom>>([.. Rooms]);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<StoredPrice>> ReadPricesAsync(PriceLookup lookup, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lookup);
        cancellationToken.ThrowIfCancellationRequested();
        LastLookup = lookup;

        return Task.FromResult<IReadOnlyList<StoredPrice>>([.. Prices]);
    }
}
