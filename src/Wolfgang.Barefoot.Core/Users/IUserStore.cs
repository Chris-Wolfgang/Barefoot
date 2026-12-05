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
}
