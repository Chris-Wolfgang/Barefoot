using System.Collections.Concurrent;
using System.Security.Claims;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// The idle rule of a session (Barefoot#58): when its person last used the site, and how long it lasts without
/// that (<see cref="SessionLifetimeOptions.Idle"/>). Every page of the session shares it, so using one keeps all of
/// them, and all of them end together.
/// </summary>
/// <remarks>
/// <para>
/// Only the person counts: a page they open, and the pointer, keyboard or touch in an open page, which
/// <c>wwwroot/session-activity.js</c> reports to <see cref="ReportPath"/>. A timer, the circuit's own requests
/// and a page that loads itself again do not (<see cref="IsByPerson"/>).
/// </para>
/// <para>
/// It is kept in memory, like the ended sessions (<see cref="WebSessions"/>): a restart ends every session anyway.
/// The sign-in is a session's first use; one that is not remembered counts from when it is first seen here.
/// </para>
/// </remarks>
/// <param name="lifetimes">The configured lifetimes.</param>
/// <param name="clock">The clock they are measured on.</param>
internal sealed class SessionActivity(SessionLifetimeOptions lifetimes, TimeProvider clock)
{
    /// <summary>
    /// Where the browser reports activity (<c>POST</c>), and asks whether the session goes on without
    /// adding to it (<c>HEAD</c>). Neither calls the API (ADR 0001).
    /// </summary>
    internal const string ReportPath = "/authentication/activity";

    /// <summary>The framework's own requests for an open page: its circuit starting and reconnecting.</summary>
    private const string CircuitPath = "/_blazor";

    private static readonly TimeSpan LongestWarning = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan LongestReportInterval = TimeSpan.FromMinutes(1);

    // By session id: when it was last used, and when it is past its absolute end at the latest.
    private readonly ConcurrentDictionary<string, (DateTimeOffset Last, DateTimeOffset Until)> _used = new(StringComparer.Ordinal);



    /// <summary>The clock the rule is measured on.</summary>
    internal TimeProvider Clock => clock;



    /// <summary>How long a session lasts without activity.</summary>
    internal TimeSpan Idle => lifetimes.Idle;



    /// <summary>
    /// How long before the end the person is warned: 2 minutes, or half of a shorter lifetime. The shortest
    /// one, a minute, still leaves more than the 20 seconds WCAG 2.2.1 asks for.
    /// </summary>
    internal TimeSpan Warning => Shorter(LongestWarning, lifetimes.Idle / 2);



    /// <summary>
    /// How often the browser reports at most: once a minute, or a quarter of a shorter lifetime, so that
    /// somebody busy is never warned.
    /// </summary>
    internal TimeSpan ReportInterval => Shorter(LongestReportInterval, lifetimes.Idle / 4);



    /// <summary>How many sessions are remembered.</summary>
    internal int Count => _used.Count;



    /// <summary>How long the person's session goes on without activity; zero or less once it has ended by it.</summary>
    /// <param name="person">The person of the session.</param>
    internal TimeSpan LeftOf(ClaimsPrincipal person)
    {
        return IdOf(person) is { } id
            ? _used.GetOrAdd(id, _ => Now()).Last + lifetimes.Idle - clock.GetUtcNow()
            : TimeSpan.Zero;
    }



    /// <summary>
    /// Notes that the person uses the site now. Ask <see cref="WebSessions.Touch"/> instead: activity does not
    /// bring back a session that is over.
    /// </summary>
    /// <param name="person">The person of the session.</param>
    internal void Record(ClaimsPrincipal person)
    {
        var now = clock.GetUtcNow();

        // Past its absolute end a session is refused whatever is remembered of its use.
        foreach (var (id, use) in _used)
        {
            if (use.Until <= now)
            {
                _used.TryRemove(id, out _);
            }
        }

        if (IdOf(person) is { } session)
        {
            _used[session] = Now();
        }
    }



    /// <summary>Whether <paramref name="request"/> is the browser's own about activity, not one for a page.</summary>
    /// <param name="request">The request.</param>
    internal static bool IsOfTheReport(HttpRequest request)
    {
        return request.Path == ReportPath;
    }



    /// <summary>
    /// Whether the person made <paramref name="request"/>: a report of activity, or a page they opened. A browser
    /// says so of a page (<c>Sec-Fetch-User</c>) and leaves it out when the page loads itself again. Of one that
    /// says nothing about its requests, every request counts but the circuit's.
    /// </summary>
    /// <param name="request">The request.</param>
    internal static bool IsByPerson(HttpRequest request)
    {
        if (IsOfTheReport(request))
        {
            return HttpMethods.IsPost(request.Method);
        }

        return request.Headers.ContainsKey("Sec-Fetch-Mode")
            ? string.Equals(request.Headers["Sec-Fetch-User"], "?1", StringComparison.Ordinal)
            : !request.Path.StartsWithSegments(CircuitPath, StringComparison.OrdinalIgnoreCase);
    }



    private (DateTimeOffset Last, DateTimeOffset Until) Now()
    {
        var now = clock.GetUtcNow();

        return (now, now + lifetimes.Absolute);
    }



    private static string? IdOf(ClaimsPrincipal person)
    {
        return person.FindFirst(WebSession.IdClaim)?.Value;
    }



    private static TimeSpan Shorter(TimeSpan first, TimeSpan second)
    {
        return first < second ? first : second;
    }
}
