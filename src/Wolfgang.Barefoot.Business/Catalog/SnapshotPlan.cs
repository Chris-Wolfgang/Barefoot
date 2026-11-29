using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// What applying a catalog snapshot would change (<see cref="SnapshotPlanner"/>; DESIGN §5). A refused
/// snapshot changes nothing: its three lists are empty and <see cref="RefusalReason"/> says why.
/// </summary>
/// <typeparam name="T">The type of a snapshot entry.</typeparam>
/// <param name="Added">The entries whose code the catalog does not hold yet, in the order of their codes.</param>
/// <param name="Updated">
/// The entries the catalog holds with other facts, or holds as no longer offered, in the order of
/// their codes. Applying one writes its facts and makes the entry offered again.
/// </param>
/// <param name="Deactivated">
/// The codes that are offered now and that the snapshot does not name, in order. They stop being
/// offered; nothing is deleted.
/// </param>
/// <param name="Warnings">One sentence per code that was left untouched (<see cref="SnapshotCodes"/>).</param>
/// <param name="RefusalReason">
/// Why the whole snapshot is refused, in one sentence (<see cref="SnapshotSafety"/>), or
/// <see langword="null"/> when it is applied.
/// </param>
public sealed record SnapshotPlan<T>
(
    IReadOnlyList<T> Added,
    IReadOnlyList<T> Updated,
    IReadOnlyList<string> Deactivated,
    IReadOnlyList<string> Warnings,
    string? RefusalReason
)
    where T : notnull
{
    /// <summary>Whether the snapshot is refused as a whole.</summary>
    public bool IsRefused => RefusalReason is not null;



    /// <summary>
    /// The plan as the API answers it once it is applied: the three counts and the warnings.
    /// </summary>
    public CatalogRefreshResponse ToResponse()
    {
        return new CatalogRefreshResponse
        (
            Added.Count,
            Updated.Count,
            Deactivated.Count,
            Warnings
        );
    }
}
