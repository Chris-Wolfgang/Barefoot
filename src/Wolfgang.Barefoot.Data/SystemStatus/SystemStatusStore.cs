using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Data.SystemStatus;

/// <summary>
/// Counts what the System dashboard shows from the database (DESIGN §12; Barefoot#115).
/// </summary>
public sealed class SystemStatusStore : ISystemStatusStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Creates a store over the context of one request.
    /// </summary>
    /// <param name="context">The context.</param>
    public SystemStatusStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<DashboardCounts> ReadCountsAsync(DateTimeOffset monthStartUtc, CancellationToken cancellationToken)
    {
        var sent = await _context
            .DigestDeliveries
            .CountAsync(delivery => delivery.SentUtc >= monthStartUtc, cancellationToken)
            .ConfigureAwait(false);

        var failed = await _context
            .DigestDeliveries
            .CountAsync(delivery => delivery.Status == DeliveryStatus.Failed && delivery.CreatedUtc >= monthStartUtc, cancellationToken)
            .ConfigureAwait(false);

        // The seeded Unassigned user never signed in.
        var users = await _context
            .AppUsers
            .CountAsync(user => user.Oid != AppUser.UnassignedOid, cancellationToken)
            .ConfigureAwait(false);

        var active = _context
            .SearchMatrices
            .Where(search => search.Status == SearchStatus.Active);

        var activeUsers = await active
            .Select(search => search.OwnerId)
            .Distinct()
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        var activeSearches = await active
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);

        var withoutZone = await _context
            .Airports
            .CountAsync(airport => airport.TimeZoneId == null, cancellationToken)
            .ConfigureAwait(false);

        return new DashboardCounts(sent, failed, users, activeUsers, activeSearches, withoutZone);
    }
}
