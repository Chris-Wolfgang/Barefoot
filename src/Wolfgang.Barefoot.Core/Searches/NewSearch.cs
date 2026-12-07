using Wolfgang.Barefoot.Contracts.Searches;

namespace Wolfgang.Barefoot.Core.Searches;

/// <summary>
/// A search to store for the first time (DESIGN §4). It is stored as a Draft.
/// </summary>
/// <param name="OwnerId">The user the search belongs to.</param>
/// <param name="Definition">What the search looks for, as it is to be stored.</param>
/// <param name="CreatedUtc">
/// When it is created. Searches with the same run order run in the order they were created.
/// </param>
public sealed record NewSearch(Guid OwnerId, SearchDefinition Definition, DateTimeOffset CreatedUtc);
