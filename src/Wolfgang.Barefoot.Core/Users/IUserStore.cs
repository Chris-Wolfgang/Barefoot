using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Paging;

namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// The people who have signed in (ADR 0004 §8).
/// </summary>
public interface IUserStore
{
    /// <summary>
    /// One person, or <see langword="null"/> when nobody with that id has signed in.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<StoredUser?> FindAsync(Guid oid, CancellationToken cancellationToken);



    /// <summary>
    /// One page of the people who have signed in, narrowed by the filter, in the order the query
    /// names (<see cref="UserLists"/>). The seeded "Unassigned" user is not a person and is never listed.
    /// </summary>
    /// <param name="filter">What to narrow the list to.</param>
    /// <param name="query">Which page, in which order.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    Task<Page<StoredUser>> ListAsync
    (
        UserFilter filter,
        PageQuery query,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Records a sign-in: stores the person the first time, and afterwards brings their name,
    /// address, role and last-seen instant up to date. Safe to repeat.
    /// </summary>
    /// <param name="signIn">What the sign-in says about the person.</param>
    /// <param name="seenUtc">When they signed in.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>The person as stored after the sign-in.</returns>
    Task<StoredUser> RecordSignInAsync
    (
        SignIn signIn,
        DateTimeOffset seenUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Records that a person accepted a version of the terms of use (ADR 0008 §6). A person who
    /// has already accepted that version is left as they are: the first instant is the one kept.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="version">The version of the terms they accepted.</param>
    /// <param name="acceptedUtc">When they accepted it.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The person as stored afterwards, or <see langword="null"/> when nobody with that id has
    /// signed in: nothing is stored then.
    /// </returns>
    Task<StoredUser?> AcceptTermsAsync
    (
        Guid oid,
        int version,
        DateTimeOffset acceptedUtc,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Replaces a person's own preferences, when their row is still at the version the caller read
    /// (ADR 0012 §3).
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="version">The version their row was read at.</param>
    /// <param name="profile">The preferences.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The person as stored afterwards, or <see langword="null"/> when no row has that id at that
    /// version: the person is not known, or their row has changed since. Nothing is stored then.
    /// </returns>
    Task<StoredUser?> UpdateProfileAsync
    (
        Guid oid,
        long version,
        UserProfile profile,
        CancellationToken cancellationToken
    );



    /// <summary>
    /// Ends every session a person has (ADR 0005): a sign-in older than the instant given is no
    /// longer honoured. It is applied when their row is still at the version the caller read
    /// (ADR 0012 §3).
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="version">The version their row was read at.</param>
    /// <param name="validAfterUtc">The instant a sign-in has to be newer than.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    /// <returns>
    /// The person as stored afterwards, or <see langword="null"/> when no row has that id at that
    /// version: the person is not known, or their row has changed since. Nothing is stored then.
    /// </returns>
    Task<StoredUser?> EndSessionsAsync
    (
        Guid oid,
        long version,
        DateTimeOffset validAfterUtc,
        CancellationToken cancellationToken
    );
}
