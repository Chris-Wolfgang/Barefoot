using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Paging;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.TestKit;

/// <summary>
/// The people who have signed in, held in memory, for tests of the service that keeps them. Like
/// the real store, an edit raises a person's version by one, and a sign-in that changes nothing
/// but the instant or an acceptance of terms already accepted leaves it alone.
/// </summary>
public sealed class InMemoryUserStore : IUserStore
{
    private readonly Dictionary<Guid, StoredUser> _users = [];



    /// <summary>
    /// Puts a person into the store as given, replacing whoever has that id.
    /// </summary>
    /// <param name="user">The person.</param>
    public void Put(StoredUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        _users[user.Oid] = user;
    }



    /// <inheritdoc />
    public Task<StoredUser?> FindAsync(Guid oid, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_users.GetValueOrDefault(oid));
    }



    /// <inheritdoc />
    public Task<Page<StoredUser>> ListAsync
    (
        UserFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(query);
        cancellationToken.ThrowIfCancellationRequested();

        var text = filter.Find?.Trim() ?? string.Empty;
        var matching = _users
            .Values
            .Where
            (
                user => user.Oid != AppUser.UnassignedOid
                    && (!filter.CanOwnSearchOnly || user.DisclaimerVersionAccepted == Terms.CurrentVersion)
                    && (user.DisplayName.Contains(text, StringComparison.OrdinalIgnoreCase) || user.Email.Contains(text, StringComparison.OrdinalIgnoreCase))
            )
            .ToList();
        var cursor = query.Cursor;
        var ascending = query.Sort.IsDescending == (cursor?.IsBefore == true);
        var sign = ascending ? 1 : -1;
        var beyond = cursor is null
            ? matching
            : matching.Where
            (
                user => Math.Sign(string.CompareOrdinal(user.DisplayName, cursor.SortValue)) == sign
                    || (string.Equals(user.DisplayName, cursor.SortValue, StringComparison.Ordinal) && Math.Sign(user.Oid.CompareTo(cursor.RowId)) == sign)
            );
        var ordered = ascending
            ? beyond
                .OrderBy(user => user.DisplayName, StringComparer.Ordinal)
                .ThenBy(user => user.Oid)
            : beyond
                .OrderByDescending(user => user.DisplayName, StringComparer.Ordinal)
                .ThenByDescending(user => user.Oid);

        return Task.FromResult
        (
            PageSlice.Of
            (
                query,
                ordered
                    .Take(query.Size + 1)
                    .ToList(),
                matching.Count,
                user => (user.DisplayName, user.Oid)
            )
        );
    }



    /// <inheritdoc />
    public Task<StoredUser> RecordSignInAsync
    (
        SignIn signIn,
        DateTimeOffset seenUtc,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(signIn);
        cancellationToken.ThrowIfCancellationRequested();

        var signedIn = _users.TryGetValue(signIn.Oid, out var known)
            ? SeenAgain(known, signIn, seenUtc)
            : SeenFirst(signIn, seenUtc);
        _users[signIn.Oid] = signedIn;

        return Task.FromResult(signedIn);
    }



    /// <inheritdoc />
    public Task<StoredUser?> AcceptTermsAsync
    (
        Guid oid,
        int version,
        DateTimeOffset acceptedUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_users.TryGetValue(oid, out var known) || known.DisclaimerVersionAccepted == version)
        {
            return Task.FromResult(known);
        }

        var accepted = known with
        {
            DisclaimerVersionAccepted = version,
            DisclaimerAcceptedUtc = acceptedUtc,
            Version = known.Version + 1,
        };
        _users[oid] = accepted;

        return Task.FromResult<StoredUser?>(accepted);
    }



    /// <inheritdoc />
    public Task<StoredUser?> UpdateProfileAsync
    (
        Guid oid,
        long version,
        UserProfile profile,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(profile);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_users.TryGetValue(oid, out var known) || known.Version != version)
        {
            return Task.FromResult<StoredUser?>(null);
        }

        var updated = known with
        {
            TimeZoneId = profile.TimeZoneId,
            DefaultAdultCount = profile.DefaultAdultCount,
            DefaultChildCount = profile.DefaultChildCount,
            DefaultInfantCount = profile.DefaultInfantCount,
            Version = known.Version + 1,
        };
        _users[oid] = updated;

        return Task.FromResult<StoredUser?>(updated);
    }



    /// <inheritdoc />
    public Task<StoredUser?> EndSessionsAsync
    (
        Guid oid,
        long version,
        DateTimeOffset validAfterUtc,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!_users.TryGetValue(oid, out var known) || known.Version != version)
        {
            return Task.FromResult<StoredUser?>(null);
        }

        var ended = known with { SessionsValidAfterUtc = validAfterUtc, Version = known.Version + 1 };
        _users[oid] = ended;

        return Task.FromResult<StoredUser?>(ended);
    }



    private static StoredUser SeenFirst(SignIn signIn, DateTimeOffset seenUtc)
    {
        return new StoredUser
        {
            Oid = signIn.Oid,
            DisplayName = signIn.DisplayName,
            Email = signIn.Email,
            Role = signIn.Role,
            LastSeenUtc = seenUtc,
            DefaultAdultCount = SignIn.FirstDefaultAdultCount,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }



    private static StoredUser SeenAgain
    (
        StoredUser known,
        SignIn signIn,
        DateTimeOffset seenUtc
    )
    {
        var seen = known with
        {
            DisplayName = signIn.DisplayName,
            Email = signIn.Email,
            Role = signIn.Role,
        };

        // Only the instant differs: that is a mark, not an edit, so the version stays.
        return seen with
        {
            LastSeenUtc = seenUtc,
            Version = seen == known ? known.Version : known.Version + 1,
        };
    }
}
