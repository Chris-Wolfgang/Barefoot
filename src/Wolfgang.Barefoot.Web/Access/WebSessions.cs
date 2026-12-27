using System.Collections.Concurrent;
using System.Security.Claims;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// The sessions that were ended before their time. A page's circuit outlives the cookie it was opened with
/// and cannot remove it, so it ends the session here, on the server; the next request with that cookie is
/// then refused and the host sends the person to sign in, back to the address they asked for.
/// </summary>
/// <remarks>
/// It is kept in memory, by the random id each sign-in gives its session (<see cref="WebSession.IdClaim"/>):
/// a session that starts afterwards is another one and is not touched. An entry is dropped once the absolute
/// lifetime refuses the session anyway. A restart forgets them all, and ends every session with them, as it
/// empties the token cache (<see cref="WebSignIn.DropWithoutCachedTokenAsync"/>).
/// </remarks>
/// <param name="lifetimes">The configured lifetimes.</param>
/// <param name="clock">The clock they are measured on.</param>
/// <param name="log">Where an ended session is logged, without saying whose it is.</param>
internal sealed class WebSessions(SessionLifetimeOptions lifetimes, TimeProvider clock, ILogger log)
{
    /// <summary>
    /// How old a session is before it is replaced without asking the person. A younger one has just come
    /// from Entra: when it is refused too, signing in again at once would not help and could go round for
    /// ever, so the person is told and decides.
    /// </summary>
    internal static readonly TimeSpan ReplaceAfter = TimeSpan.FromMinutes(5);

    // The ended sessions, by id: when each reaches its absolute end at the latest, and whether only its token was lost.
    private readonly ConcurrentDictionary<string, (DateTimeOffset Until, bool LostToken)> _ended = new(StringComparer.Ordinal);



    /// <summary>The idle rule: when each session was last used, and how long it lasts without that.</summary>
    internal SessionActivity Activity { get; } = new(lifetimes, clock);



    /// <summary>How many ended sessions are remembered.</summary>
    internal int EndedCount => _ended.Count;



    /// <summary>Ends the person's session: no request and no API call is made with it again.</summary>
    /// <param name="person">The person of the session.</param>
    /// <param name="lostToken">Whether it is ended only because no API token can be had for it without a prompt.</param>
    internal void End(ClaimsPrincipal person, bool lostToken)
    {
        var now = clock.GetUtcNow();

        foreach (var (id, ended) in _ended)
        {
            if (ended.Until <= now)
            {
                _ended.TryRemove(id, out _);
            }
        }

        if (person.FindFirst(WebSession.IdClaim)?.Value is { } session)
        {
            _ended[session] = (now + lifetimes.Absolute, lostToken);
            log.LogInformation("A session was ended; its person is sent to sign in again.");
        }
    }



    /// <summary>Whether the person's session was ended. One without an id is taken as ended.</summary>
    /// <param name="person">The person of the session.</param>
    internal bool HasEnded(ClaimsPrincipal person)
    {
        return person.FindFirst(WebSession.IdClaim) is not { } id || _ended.ContainsKey(id.Value);
    }



    /// <summary>
    /// Whether the person's session was ended only because its token was lost: they are returning, and Entra
    /// signs them in without a prompt while their session with it lasts.
    /// </summary>
    /// <param name="person">The person of the session.</param>
    internal bool HasLostToken(ClaimsPrincipal person)
    {
        return person.FindFirst(WebSession.IdClaim) is { } id
            && _ended.TryGetValue(id.Value, out var ended)
            && ended.LostToken;
    }



    /// <summary>
    /// Whether the person's session is over: it was ended, it reached its absolute lifetime, or it was not used
    /// for the idle one (<see cref="Activity"/>).
    /// </summary>
    /// <param name="person">The person of the session.</param>
    internal bool IsOver(ClaimsPrincipal person)
    {
        return HasEnded(person)
            || !WebSession.IsWithin(person, lifetimes.Absolute, clock.GetUtcNow())
            || Activity.LeftOf(person) <= TimeSpan.Zero;
    }



    /// <summary>Notes that the person uses the site now, unless their session is over: that is final.</summary>
    /// <param name="person">The person of the session.</param>
    /// <returns>Whether the session goes on.</returns>
    internal bool Touch(ClaimsPrincipal person)
    {
        if (IsOver(person))
        {
            return false;
        }

        Activity.Record(person);

        return true;
    }



    /// <summary>
    /// Whether the session is old enough (<see cref="ReplaceAfter"/>) to be replaced without asking the
    /// person. One that does not say when it began is not.
    /// </summary>
    /// <param name="person">The person of the session.</param>
    internal bool CanBeReplaced(ClaimsPrincipal person)
    {
        return person.HasClaim(claim => string.Equals(claim.Type, WebSession.SignedInAtClaim, StringComparison.Ordinal))
            && !WebSession.IsWithin(person, ReplaceAfter, clock.GetUtcNow());
    }
}
