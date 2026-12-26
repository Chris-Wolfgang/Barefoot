using Microsoft.EntityFrameworkCore;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Paging;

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

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
    }



    /// <inheritdoc />
    public async Task<Page<StoredUser>> ListAsync
    (
        UserFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);

        var matching = Matching(filter);

        // The total is counted once, for the first page; later pages carry it in their cursor.
        var total = query.Cursor is null
            ? await matching.CountAsync(cancellationToken).ConfigureAwait(false)
            : 0;

        // Serves: one page of people in name order, by the index on app_user (display_name, oid),
        // where the id breaks the ties between two people of the same name.
        var fetched = await Keyset
            .FromCursor(matching, query, user => user.DisplayName, user => user.Oid)
            .Take(query.Size + 1)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var oids = fetched
            .Select(user => user.Oid)
            .ToList();

        // Serves: how many of each listed person's searches are Active, in one query. Uses the
        // unique index on search_matrix (owner_id, normalized_name) to find their searches.
        var activeCounts = await _context
            .SearchMatrices
            .Where(search => oids.Contains(search.OwnerId) && search.Status == SearchStatus.Active)
            .GroupBy(search => search.OwnerId)
            .Select(owned => new { Owner = owned.Key, Count = owned.Count() })
            .ToDictionaryAsync(owned => owned.Owner, owned => owned.Count, cancellationToken)
            .ConfigureAwait(false);

        return PageSlice.Of
        (
            query,
            fetched
                .Select(user => StoredOf(user, activeCounts.GetValueOrDefault(user.Oid)))
                .ToList(),
            total,
            user => (user.DisplayName, user.Oid)
        );
    }



    /// <inheritdoc />
    public async Task<StoredUser> RecordSignInAsync
    (
        SignIn signIn,
        DateTimeOffset seenUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(signIn);

        try
        {
            return await ApplySignInAsync(signIn, seenUtc, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another request of the same person wrote their row between this read and this write:
            // their first sign-in in another tab, or an edit that moved the version. The row is
            // read again and the sign-in applied once more; a second failure goes on.
            _context.ChangeTracker.Clear();

            return await ApplySignInAsync(signIn, seenUtc, cancellationToken).ConfigureAwait(false);
        }
    }



    /// <inheritdoc />
    public async Task<StoredUser?> AcceptTermsAsync
    (
        Guid oid,
        int version,
        DateTimeOffset acceptedUtc,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await ApplyAcceptanceAsync(oid, version, acceptedUtc, cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request changed the person's row between this read and this write. The
            // acceptance does not depend on what they changed, so the row is read again and the
            // acceptance applied once more; a second failure goes on.
            _context.ChangeTracker.Clear();

            return await ApplyAcceptanceAsync(oid, version, acceptedUtc, cancellationToken).ConfigureAwait(false);
        }
    }



    /// <inheritdoc />
    public async Task<StoredUser?> UpdateProfileAsync
    (
        Guid oid,
        long version,
        UserProfile profile,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(profile);

        // Serves: one person by their key, to change, when their row is at the version given.
        var user = await _context
            .AppUsers
            .SingleOrDefaultAsync(stored => stored.Oid == oid && stored.Version == version, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return null;
        }

        user.TimeZoneId = profile.TimeZoneId;
        user.DefaultAdultCount = profile.DefaultAdultCount;
        user.DefaultChildCount = profile.DefaultChildCount;
        user.DefaultInfantCount = profile.DefaultInfantCount;

        if (!await SaveUnlessStaleAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
    }



    /// <inheritdoc />
    public async Task<StoredUser?> EndSessionsAsync
    (
        Guid oid,
        long version,
        DateTimeOffset validAfterUtc,
        CancellationToken cancellationToken
    )
    {
        // Serves: one person by their key, to change, when their row is at the version given.
        var user = await _context
            .AppUsers
            .SingleOrDefaultAsync(stored => stored.Oid == oid && stored.Version == version, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return null;
        }

        user.SessionsValidAfterUtc = validAfterUtc;

        if (!await SaveUnlessStaleAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
    }



    /// <summary>
    /// The people who match the filter, unordered, without the Unassigned user; when the filter asks for it, only those who accepted the current terms.
    /// </summary>
    private IQueryable<AppUser> Matching(UserFilter filter)
    {
        var matching = _context
            .AppUsers
            .AsNoTracking()
            .Where(user => user.Oid != AppUser.UnassignedOid);

        if (filter.CanOwnSearchOnly)
        {
            matching = matching.Where(user => user.DisclaimerVersionAccepted == Terms.CurrentVersion);
        }

        if (string.IsNullOrWhiteSpace(filter.Find))
        {
            return matching;
        }

        // Case is ignored: both sides are made upper case, the same on any database's collation.
        var text = filter
            .Find
            .Trim()
            .ToUpperInvariant();

        return matching.Where(user => user.DisplayName.ToUpper().Contains(text) || user.Email.ToUpper().Contains(text));
    }



    private async Task<StoredUser> ApplySignInAsync
    (
        SignIn signIn,
        DateTimeOffset seenUtc,
        CancellationToken cancellationToken
    )
    {
        // Serves: one person by their key, to change.
        var user = await _context
            .AppUsers
            .SingleOrDefaultAsync(stored => stored.Oid == signIn.Oid, cancellationToken)
            .ConfigureAwait(false);

        user ??= Add(signIn);

        user.DisplayName = signIn.DisplayName;
        user.Email = signIn.Email;
        user.Role = signIn.Role;
        user.LastSeenUtc = seenUtc;

        await _context
            .SaveAsync(cancellationToken)
            .ConfigureAwait(false);

        return StoredOf(user, await CountActiveSearchesAsync(user.Oid, cancellationToken).ConfigureAwait(false));
    }



    private async Task<StoredUser?> ApplyAcceptanceAsync
    (
        Guid oid,
        int version,
        DateTimeOffset acceptedUtc,
        CancellationToken cancellationToken
    )
    {
        // Serves: one person by their key, to change.
        var user = await _context
            .AppUsers
            .SingleOrDefaultAsync(stored => stored.Oid == oid, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return null;
        }

        if (user.DisclaimerVersionAccepted != version)
        {
            user.DisclaimerVersionAccepted = version;
            user.DisclaimerAcceptedUtc = acceptedUtc;

            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
    }



    /// <summary>
    /// Saves the change put into the context, unless the row changed since it was read.
    /// </summary>
    /// <returns><see langword="false"/> when another request changed the row first: nothing is stored then.</returns>
    private async Task<bool> SaveUnlessStaleAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context
                .SaveAsync(cancellationToken)
                .ConfigureAwait(false);

            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();

            return false;
        }
    }



    /// <summary>
    /// Puts a new person into the context; nothing is written until the context is saved.
    /// </summary>
    private AppUser Add(SignIn signIn)
    {
        var added = new AppUser
        {
            Oid = signIn.Oid,
            DisplayName = signIn.DisplayName,
            Email = signIn.Email,
            DefaultAdultCount = SignIn.FirstDefaultAdultCount,
        };
        _context.AppUsers.Add(added);

        return added;
    }



    private Task<int> CountActiveSearchesAsync(Guid oid, CancellationToken cancellationToken)
    {
        // Serves: how many of one person's searches are Active. Uses the unique index on
        // search_matrix (owner_id, normalized_name) to find the person's searches.
        return _context
            .SearchMatrices
            .CountAsync(search => search.OwnerId == oid && search.Status == SearchStatus.Active, cancellationToken);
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
