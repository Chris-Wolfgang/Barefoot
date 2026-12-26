namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// The person's session is over, so no API token is acquired for it: it reached its idle or absolute lifetime or
/// was ended (<see cref="WebSessions"/>) while their page stayed open. The person has to sign in again
/// (<see cref="SignInNeeded"/>).
/// </summary>
// RCS1194 asks for the three standard constructors; this exception only ever says one thing.
#pragma warning disable RCS1194
public sealed class SessionOverException() : Exception("The session is over; sign in again.");
#pragma warning restore RCS1194
