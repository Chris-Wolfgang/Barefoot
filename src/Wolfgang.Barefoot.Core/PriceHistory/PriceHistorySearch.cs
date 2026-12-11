using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.PriceHistory;

/// <summary>
/// What a price history needs of the search it is read for (<see cref="IPriceHistoryStore.ReadSearchAsync"/>).
/// </summary>
/// <param name="OwnerId">The search's owner.</param>
/// <param name="NightCount">The length of the stay.</param>
/// <param name="AdultCount">The number of adults.</param>
/// <param name="ChildCount">The number of children.</param>
/// <param name="InfantCount">The number of infants.</param>
/// <param name="Cabin">The cabin its flights are priced in, or <see langword="null"/> for none chosen.</param>
/// <param name="ResortIds">The search's resorts.</param>
public sealed record PriceHistorySearch
(
    Guid OwnerId,
    int NightCount,
    int AdultCount,
    int ChildCount,
    int InfantCount,
    Cabin? Cabin,
    IReadOnlyCollection<Guid> ResortIds
);
