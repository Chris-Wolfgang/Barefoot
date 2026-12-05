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

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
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
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return StoredOf(user, await CountActiveSearchesAsync(user.Oid, cancellationToken).ConfigureAwait(false));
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
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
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

        await _context
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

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

        await _context
            .SaveChangesAsync(cancellationToken)
            .ConfigureAwait(false);

        return StoredOf(user, await CountActiveSearchesAsync(oid, cancellationToken).ConfigureAwait(false));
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
