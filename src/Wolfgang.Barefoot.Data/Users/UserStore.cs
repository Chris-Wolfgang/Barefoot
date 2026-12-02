using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Data.Users;

/// <summary>
/// The people who have signed in, kept in the database (ADR 0004 §8).
/// </summary>
public sealed class UserStore : IUserStore
{
    private readonly BarefootDbContext _context;



    /// <summary>
    /// Makes the store.
    /// </summary>
    /// <param name="context">The database.</param>
    public UserStore(BarefootDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }



    /// <inheritdoc />
    public async Task<StoredUser?> FindAsync(Guid oid, CancellationToken cancellationToken)
    {
        // Serves: one person by their key.
        var user = await _context
            .AppUsers
            .AsNoTracking()
            .SingleOrDefaultAsync(stored => stored.Oid == oid, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return null;
        }

        // Serves: how many of one person's searches are Active. Uses the unique index on
        // search_matrix (owner_id, normalized_name) to find the person's searches.
        var active = await _context
            .SearchMatrices
            .CountAsync(search => search.OwnerId == oid && search.Status == SearchStatus.Active, cancellationToken)
            .ConfigureAwait(false);

        return StoredOf(user, active);
    }



    private static StoredUser StoredOf(AppUser user, int activeSearchCount)
    {
        return new StoredUser
        {
            Oid = user.Oid,
            DisplayName = user.DisplayName,
            Email = user.Email,
            Role = user.Role,
            LastSeenUtc = user.LastSeenUtc,
            DisclaimerVersionAccepted = user.DisclaimerVersionAccepted,
            DisclaimerAcceptedUtc = user.DisclaimerAcceptedUtc,
            TimeZoneId = user.TimeZoneId,
            DefaultAdultCount = user.DefaultAdultCount,
            DefaultChildCount = user.DefaultChildCount,
            DefaultInfantCount = user.DefaultInfantCount,
            SessionsValidAfterUtc = user.SessionsValidAfterUtc,
            Version = user.Version,
            ActiveSearchCount = activeSearchCount,
        };
    }
}
