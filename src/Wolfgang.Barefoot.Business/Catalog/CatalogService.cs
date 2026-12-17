using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Business.Catalog;

/// <summary>
/// Keeps the catalog in step with the booking site (DESIGN §5; Barefoot#90): it compares a snapshot
/// with what the catalog holds (<see cref="SnapshotPlanner"/>), has the store apply the differences
/// and record the snapshot, and refuses a suspicious snapshot as a whole (ADR 0017 §6).
/// </summary>
public sealed class CatalogService : ICatalogService
{
    private readonly ICatalogStore _store;

    private readonly TimeProvider _clock;



    /// <summary>
    /// Makes the service.
    /// </summary>
    /// <param name="store">Reads and writes the catalog.</param>
    /// <param name="clock">Tells when a snapshot was received.</param>
    public CatalogService(ICatalogStore store, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(clock);

        _store = store;
        _clock = clock;
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// The snapshot was refused (<see cref="CatalogErrors.SnapshotRefused"/>). Nothing was changed, and
    /// the refusal was recorded.
    /// </exception>
    public async Task<CatalogRefreshResponse> RefreshAirportsAsync(AirportSnapshot snapshot, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : without it the catalog is read and SnapshotCodes.Settle refuses the null snapshot with the same ArgumentNullException for 'snapshot', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(snapshot);

        var receivedUtc = _clock.GetUtcNow();
        var catalog = await _store
            .ReadAirportsAsync(cancellationToken)
            .ConfigureAwait(false);
        var plan = SnapshotPlanner.Plan(snapshot, catalog);

        await _store
            .ApplyAsync(Changes(plan, receivedUtc), cancellationToken)
            .ConfigureAwait(false);

        return Answer(plan);
    }



    /// <inheritdoc />
    /// <exception cref="ErrorCodeException">
    /// The snapshot was refused (<see cref="CatalogErrors.SnapshotRefused"/>). Nothing was changed, and
    /// the refusal was recorded.
    /// </exception>
    public async Task<CatalogRefreshResponse> RefreshResortsAsync(ResortSnapshot snapshot, CancellationToken cancellationToken)
    {
        // Stryker disable once Statement : without it the catalog is read and SnapshotCodes.Settle refuses the null snapshot with the same ArgumentNullException for 'snapshot', so removing the check changes nothing a test can see.
        ArgumentNullException.ThrowIfNull(snapshot);

        var receivedUtc = _clock.GetUtcNow();
        var catalog = await _store
            .ReadResortsAsync(cancellationToken)
            .ConfigureAwait(false);
        var airports = await _store
            .ReadAirportsAsync(cancellationToken)
            .ConfigureAwait(false);
        var plan = SnapshotPlanner.Plan(snapshot, catalog, airports.Select(airport => airport.Facts.Code));

        await _store
            .ApplyAsync(Changes(plan, receivedUtc), cancellationToken)
            .ConfigureAwait(false);

        return Answer(plan);
    }



    private static CatalogChanges<T> Changes<T>(SnapshotPlan<T> plan, DateTimeOffset receivedUtc)
        where T : notnull
    {
        return new CatalogChanges<T>
        (
            receivedUtc,
            plan.Added,
            plan.Updated,
            plan.Deactivated,
            plan.Warnings.Count,
            plan.RefusalReason
        );
    }



    private static CatalogRefreshResponse Answer<T>(SnapshotPlan<T> plan)
        where T : notnull
    {
        if (plan.RefusalReason is not null)
        {
            throw new ErrorCodeException(CatalogErrors.SnapshotRefused, plan.RefusalReason);
        }

        return plan.ToResponse();
    }
}
