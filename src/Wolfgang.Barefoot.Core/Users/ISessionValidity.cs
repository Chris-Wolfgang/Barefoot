namespace Wolfgang.Barefoot.Core.Users;

/// <summary>
/// When a person's sign-ins start to be honoured again after an Admin signed them out everywhere
/// (ADR 0005): a token issued before that instant is refused. It is asked on every request, so an
/// answer may be a few seconds old.
/// </summary>
public interface ISessionValidity
{
    /// <summary>
    /// The instant a sign-in of the person has to be newer than, or <see langword="null"/> when no
    /// Admin has signed them out everywhere or nobody with that id has signed in.
    /// </summary>
    /// <param name="oid">The person's object id in the directory.</param>
    /// <param name="cancellationToken">Stops the call.</param>
    ValueTask<DateTimeOffset?> ValidAfterAsync(Guid oid, CancellationToken cancellationToken);
}
