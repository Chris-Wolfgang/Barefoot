namespace Wolfgang.Barefoot.Core.Catalog;

/// <summary>
/// What one snapshot changes in the catalog, and what is recorded about it (<see cref="ICatalogStore"/>;
/// ADR 0017 §5). A refused snapshot has three empty lists and a <paramref name="RefusalReason"/>: building
/// one with a reason and any entry to add, update or deactivate throws (Barefoot#948).
/// </summary>
/// <typeparam name="T">The type of a snapshot entry.</typeparam>
/// <param name="ReceivedUtc">When the snapshot was received.</param>
/// <param name="Added">The entries to add. Each code is in its stored form and is not in the catalog.</param>
/// <param name="Updated">
/// The entries whose facts replace what the catalog holds for their code. Each becomes offered again.
/// </param>
/// <param name="Deactivated">The codes that stop being offered. Nothing is deleted.</param>
/// <param name="WarningCount">How many entries were left untouched with a warning.</param>
/// <param name="RefusalReason">
/// Why the whole snapshot was refused, in one sentence, or <see langword="null"/> when it is applied.
/// When it is given, <paramref name="Added"/>, <paramref name="Updated"/> and <paramref name="Deactivated"/>
/// must be empty.
/// </param>
/// <exception cref="ArgumentException">
/// <paramref name="RefusalReason"/> is given and <paramref name="Added"/>, <paramref name="Updated"/> or
/// <paramref name="Deactivated"/> holds an entry.
/// </exception>
public sealed record CatalogChanges<T>
(
    DateTimeOffset ReceivedUtc,
    IReadOnlyList<T> Added,
    IReadOnlyList<T> Updated,
    IReadOnlyList<string> Deactivated,
    int WarningCount,
    string? RefusalReason
)
    where T : notnull
{
    /// <summary>
    /// Why the whole snapshot was refused, in one sentence, or <see langword="null"/> when it is applied.
    /// A refused snapshot changes nothing, so its three lists are empty.
    /// </summary>
    public string? RefusalReason { get; init; } = Refusal(RefusalReason, Added, Updated, Deactivated);



    private static string? Refusal
    (
        string? refusalReason,
        IReadOnlyList<T> added,
        IReadOnlyList<T> updated,
        IReadOnlyList<string> deactivated
    )
    {
        if (refusalReason is not null && (added.Count > 0 || updated.Count > 0 || deactivated.Count > 0))
        {
            throw new ArgumentException
            (
                "A refused snapshot changes nothing: it cannot add, update or deactivate an entry.",
                nameof(RefusalReason)
            );
        }

        return refusalReason;
    }
}
