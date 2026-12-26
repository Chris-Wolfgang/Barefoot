using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The catalog of airports and resorts held in memory, for tests of code that refreshes it. It
/// applies what it is given the way the real store does, and keeps every set of changes it was
/// given, so a test can tell what was recorded about a snapshot.
/// </summary>
public sealed class InMemoryCatalogStore : ICatalogStore
{
    private readonly SortedDictionary<string, CatalogEntry<AirportSnapshotEntry>> _airports = new(StringComparer.Ordinal);

    private readonly SortedDictionary<string, CatalogEntry<ResortSnapshotEntry>> _resorts = new(StringComparer.Ordinal);

    private readonly List<CatalogChanges<AirportSnapshotEntry>> _airportRefreshes = [];

    private readonly List<CatalogChanges<ResortSnapshotEntry>> _resortRefreshes = [];



    /// <summary>Every set of airport changes the store was given, oldest first.</summary>
    public IReadOnlyList<CatalogChanges<AirportSnapshotEntry>> AirportRefreshes => _airportRefreshes;



    /// <summary>Every set of resort changes the store was given, oldest first.</summary>
    public IReadOnlyList<CatalogChanges<ResortSnapshotEntry>> ResortRefreshes => _resortRefreshes;



    /// <summary>
    /// Puts an airport in the catalog, in place of the one with the same code.
    /// </summary>
    /// <param name="facts">The airport. Its code is taken as given.</param>
    /// <param name="isActive">Whether one can fly from it.</param>
    public void Hold(AirportSnapshotEntry facts, bool isActive = true)
    {
        ArgumentNullException.ThrowIfNull(facts);

        _airports[facts.Code] = new CatalogEntry<AirportSnapshotEntry>(facts, isActive);
    }



    /// <summary>
    /// Puts a resort in the catalog, in place of the one with the same code.
    /// </summary>
    /// <param name="facts">The resort. Its code is taken as given.</param>
    /// <param name="isActive">Whether it is online.</param>
    public void Hold(ResortSnapshotEntry facts, bool isActive = true)
    {
        ArgumentNullException.ThrowIfNull(facts);

        _resorts[facts.Code] = new CatalogEntry<ResortSnapshotEntry>(AsStored(facts), isActive);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<CatalogEntry<AirportSnapshotEntry>>> ReadAirportsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<CatalogEntry<AirportSnapshotEntry>> held = [.. _airports.Values];

        return Task.FromResult(held);
    }



    /// <inheritdoc />
    public Task<IReadOnlyList<CatalogEntry<ResortSnapshotEntry>>> ReadResortsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IReadOnlyList<CatalogEntry<ResortSnapshotEntry>> held = [.. _resorts.Values];

        return Task.FromResult(held);
    }



    /// <inheritdoc />
    public Task ApplyAsync(CatalogChanges<AirportSnapshotEntry> changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);
        cancellationToken.ThrowIfCancellationRequested();

        Apply(_airports, changes, entry => entry.Code);
        _airportRefreshes.Add(changes);

        return Task.CompletedTask;
    }



    /// <inheritdoc />
    public Task ApplyAsync(CatalogChanges<ResortSnapshotEntry> changes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(changes);
        cancellationToken.ThrowIfCancellationRequested();

        Apply
        (
            _resorts,
            changes with
            {
                Added = [.. changes.Added.Select(AsStored)],
                Updated = [.. changes.Updated.Select(AsStored)],
            },
            entry => entry.Code
        );
        _resortRefreshes.Add(changes);

        return Task.CompletedTask;
    }



    /// <summary>
    /// A resort as the database keeps it: a gateway is a link to an airport the catalog holds, so a
    /// code that names no held airport is kept as no gateway, and stays none until the resort is
    /// written again.
    /// </summary>
    private ResortSnapshotEntry AsStored(ResortSnapshotEntry facts)
    {
        return facts.GatewayAirportCode is { } gateway && !_airports.ContainsKey(gateway)
            ? facts with { GatewayAirportCode = null }
            : facts;
    }



    private static void Apply<T>
    (
        SortedDictionary<string, CatalogEntry<T>> held,
        CatalogChanges<T> changes,
        Func<T, string> codeOf
    )
        where T : notnull
    {
        // The database refuses both: a code is unique, and a change is written to a row it holds.
        var alreadyHeld = changes
            .Added
            .Select(codeOf)
            .FirstOrDefault(held.ContainsKey);

        if (alreadyHeld is not null)
        {
            throw new InvalidOperationException($"The catalog already holds '{alreadyHeld}'; it cannot be added.");
        }

        var notHeld = changes
            .Updated
            .Select(codeOf)
            .FirstOrDefault(code => !held.ContainsKey(code));

        if (notHeld is not null)
        {
            throw new KeyNotFoundException($"The catalog does not hold '{notHeld}'; it cannot be updated.");
        }

        // A code to deactivate must be held, or added by the same change set. Checked before any
        // change is written, so a refused change set leaves the catalog as it was, as the database does.
        var added = changes
            .Added
            .Select(codeOf)
            .ToHashSet(StringComparer.Ordinal);

        var notHeldToDeactivate = changes
            .Deactivated
            .FirstOrDefault(code => !held.ContainsKey(code) && !added.Contains(code));

        if (notHeldToDeactivate is not null)
        {
            throw new KeyNotFoundException($"The catalog does not hold '{notHeldToDeactivate}'; it cannot be deactivated.");
        }

        foreach (var entry in changes.Added.Concat(changes.Updated))
        {
            held[codeOf(entry)] = new CatalogEntry<T>(entry, IsActive: true);
        }

        foreach (var code in changes.Deactivated)
        {
            held[code] = held[code] with { IsActive = false };
        }
    }
}
