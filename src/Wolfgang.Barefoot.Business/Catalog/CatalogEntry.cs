namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// What the catalog holds for one code when a snapshot arrives (<see cref="SnapshotPlanner"/>).
/// </summary>
/// <typeparam name="T">The type of a snapshot entry.</typeparam>
/// <param name="Facts">
/// The booking site's facts as the catalog has them, in the shape of a snapshot entry, so that the
/// two can be compared. The code is in its stored form.
/// </param>
/// <param name="IsActive">
/// Whether the entry is offered now: a resort that is online, an airport one can fly from.
/// </param>
public sealed record CatalogEntry<T>(T Facts, bool IsActive)
    where T : notnull;
