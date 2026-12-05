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
}
