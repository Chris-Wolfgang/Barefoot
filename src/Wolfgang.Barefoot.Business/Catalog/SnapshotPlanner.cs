using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// Compares a catalog snapshot with what the catalog holds and says what to add, update and
/// deactivate (DESIGN §5; Barefoot#90). It settles repeated codes first (<see cref="SnapshotCodes"/>)
/// and refuses a suspicious snapshot as a whole (<see cref="SnapshotSafety"/>). It reads and writes
/// nothing: the caller loads the catalog and applies the plan.
/// </summary>
public static class SnapshotPlanner
{
    /// <summary>
    /// What applying <paramref name="snapshot"/> would change among the airports.
    /// </summary>
    /// <param name="snapshot">The airports as the scraper read them.</param>
    /// <param name="catalog">Every airport the catalog holds, one per code. An active one can be flown from.</param>
    public static SnapshotPlan<AirportSnapshotEntry> Plan
    (
        AirportSnapshot snapshot,
        IEnumerable<CatalogEntry<AirportSnapshotEntry>> catalog
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);

        return Plan
        (
            CatalogKind.Airports,
            SnapshotCodes.Settle(snapshot),
            catalog,
            entry => entry.Code,
            entry => entry
        );
    }



    /// <summary>
    /// What applying <paramref name="snapshot"/> would change among the resorts.
    /// </summary>
    /// <param name="snapshot">The resorts as the scraper read them.</param>
    /// <param name="catalog">Every resort the catalog holds, one per code. An active one is online.</param>
    /// <param name="airportCodes">
    /// The code of every airport the catalog holds. A gateway the catalog does not hold is stored as
    /// none, so a snapshot that names one is compared as naming none: the resort is not updated on
    /// every refresh for a gateway that cannot be stored.
    /// </param>
    public static SnapshotPlan<ResortSnapshotEntry> Plan
    (
        ResortSnapshot snapshot,
        IEnumerable<CatalogEntry<ResortSnapshotEntry>> catalog,
        IEnumerable<string> airportCodes
    )
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(airportCodes);

        var storable = airportCodes.ToHashSet(StringComparer.Ordinal);

        return Plan
        (
            CatalogKind.Resorts,
            SnapshotCodes.Settle(snapshot),
            catalog,
            entry => entry.Code,
            entry => entry.GatewayAirportCode is { } gateway && !storable.Contains(gateway)
                ? entry with { GatewayAirportCode = null }
                : entry
        );
    }



    private static SnapshotPlan<T> Plan<T>
    (
        CatalogKind kind,
        SnapshotEntries<T> settled,
        IEnumerable<CatalogEntry<T>> catalog,
        Func<T, string> codeOf,
        Func<T, T> asStored
    )
        where T : notnull
    {
        var held = catalog.ToDictionary(entry => codeOf(entry.Facts), StringComparer.Ordinal);

        var active = held
            .Where(entry => entry.Value.IsActive)
            .Select(entry => entry.Key)
            .Order(StringComparer.Ordinal)
            .ToList();

        var named = settled.Entries
            .Select(codeOf)
            .Concat(settled.UntouchedCodes)
            .ToHashSet(StringComparer.Ordinal);

        var refusal = SnapshotSafety.RefusalReason(kind, active, named);

        if (refusal is not null)
        {
            return new SnapshotPlan<T>([], [], [], settled.Warnings, refusal);
        }

        var added = settled.Entries
            .Where(entry => !held.ContainsKey(codeOf(entry)))
            .ToList();

        var updated = settled.Entries
            .Where(entry => held.TryGetValue(codeOf(entry), out var now) && IsOutOfDate(now, asStored(entry)))
            .ToList();

        var deactivated = active
            .Where(code => !named.Contains(code))
            .ToList();

        return new SnapshotPlan<T>(added, updated, deactivated, settled.Warnings, RefusalReason: null);
    }



    private static bool IsOutOfDate<T>(CatalogEntry<T> now, T entry)
        where T : notnull
    {
        return !now.IsActive || !now.Facts.Equals(entry);
    }
}
