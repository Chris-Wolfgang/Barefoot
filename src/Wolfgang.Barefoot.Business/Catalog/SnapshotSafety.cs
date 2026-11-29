using System.Globalization;
using Wolfgang.Barefoot.Contracts.Catalog;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// The safety rule of a catalog refresh (DESIGN §5; Barefoot#90): a snapshot that names nothing, or
/// that would take more than half of the catalog offline, is refused as a whole, so that one bad
/// scrape cannot take every resort offline at once. What happens to a refused snapshot is ADR 0017 §6.
/// </summary>
public static class SnapshotSafety
{
    /// <summary>
    /// The largest share of the active entries, in percent, that one snapshot may take offline.
    /// </summary>
    public const int MaxOfflinePercent = 50;



    /// <summary>
    /// Why the snapshot is refused, in one sentence, or <see langword="null"/> when it may be applied.
    /// </summary>
    /// <param name="kind">Which catalog the snapshot is of.</param>
    /// <param name="activeCodes">The codes of the entries that are offered now, in their stored form.</param>
    /// <param name="namedCodes">
    /// Every code the snapshot names, in its stored form (<see cref="SnapshotCodes.Normalized"/>). A
    /// code that is left untouched with a warning counts: the site still shows it.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
    public static string? RefusalReason
    (
        CatalogKind kind,
        IEnumerable<string> activeCodes,
        IEnumerable<string> namedCodes
    )
    {
        ArgumentNullException.ThrowIfNull(activeCodes);
        ArgumentNullException.ThrowIfNull(namedCodes);

        var noun = kind switch
        {
            CatalogKind.Airports => "airports",
            CatalogKind.Resorts => "resorts",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not a defined value."),
        };

        var named = namedCodes.ToHashSet(StringComparer.Ordinal);

        if (named.Count == 0)
        {
            return $"The snapshot names no {noun}. Nothing was changed.";
        }

        var active = activeCodes.ToHashSet(StringComparer.Ordinal);
        var goingOffline = active.Count(code => !named.Contains(code));

        if (goingOffline * 100 <= active.Count * MaxOfflinePercent)
        {
            return null;
        }

        return string.Create
        (
            CultureInfo.InvariantCulture,
            $"The snapshot would take {goingOffline} of the {active.Count} active {noun} offline, more than {MaxOfflinePercent} %. Nothing was changed."
        );
    }
}
