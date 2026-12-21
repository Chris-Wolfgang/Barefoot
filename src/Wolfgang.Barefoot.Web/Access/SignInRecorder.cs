using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Access;

/// <summary>
/// Tells the API that a person signed in (<c>POST /users/me/sign-in</c>), so the first sign-in creates their
/// <c>AppUser</c> row and later ones bring it up to date (Barefoot#58).
/// </summary>
/// <remarks>
/// <para>
/// The sign-in waits for the API for at most <see cref="Grace"/>. A sleeping database takes up to a minute
/// to wake (ADR 0001), so the call then goes on by itself, with the API client's own retries, while the
/// person reaches their page. When it fails for good, the person's next request after
/// <see cref="RetryInterval"/> starts it again, and never waits for it.
/// </para>
/// <para>
/// Who is not recorded yet is kept in memory. A restart forgets it, but it empties the token cache too,
/// which ends every session (<see cref="WebSignIn.DropWithoutCachedTokenAsync"/>): the person signs in
/// again and is recorded then.
/// </para>
/// <para>What went wrong is logged as a status or the name of an exception: never a token or who the person is.</para>
/// </remarks>
/// <param name="http">Makes the client the API is called with.</param>
/// <param name="clock">Times the waits.</param>
/// <param name="log">Where the outcome is logged.</param>
/// <param name="stopping">Stops a call that is under way when the host stops.</param>
internal sealed class SignInRecorder(IHttpClientFactory http, TimeProvider clock, ILogger log, CancellationToken stopping)
{
    /// <summary>The longest a sign-in waits for the API: <c>WarmUpGraceSeconds</c> of ADR 0001 §1.</summary>
    internal static readonly TimeSpan Grace = TimeSpan.FromSeconds(2);

    /// <summary>How long after a failed call the person's next request starts it again.</summary>
    internal static readonly TimeSpan RetryInterval = TimeSpan.FromMinutes(1);

    /// <summary>Marks a person whose call is under way, so no request starts a second one.</summary>
    private static readonly DateTimeOffset UnderWay = DateTimeOffset.MaxValue;

    // The people not recorded yet, by object id, and when a request may start the call again.
    private readonly ConcurrentDictionary<string, DateTimeOffset> _due = new(StringComparer.Ordinal);



    /// <summary>
    /// Records a sign-in that has just succeeded, waiting for the API for at most <see cref="Grace"/>.
    /// It never throws: a sign-in does not fail because the API cannot be reached.
    /// </summary>
    /// <param name="person">The person who signed in, whose token is in the cache.</param>
    /// <param name="tokens">Acquires their token.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal async Task RecordAsync(ClaimsPrincipal person, ITokenAcquisition tokens, string scope)
    {
        if (person.GetObjectId() is not { } id)
        {
            log.LogWarning("A sign-in cannot be recorded: it carries no object id.");

            return;
        }

        _due[id] = UnderWay;

        var call = await StartAsync(id, person, tokens, scope).ConfigureAwait(false);

        // The call never fails and ends by itself when the host stops: the wait needs no token, and only the grace cuts it short.
        await call
            .WaitAsync(Grace, clock, CancellationToken.None)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (!call.IsCompleted)
        {
            log.LogInformation("The API has not recorded a sign-in after {Grace}; the person goes on and the call continues.", Grace);
        }
    }



    /// <summary>
    /// Starts the call again for a person whose sign-in the API has not recorded, when none is under way and
    /// the last one failed at least <see cref="RetryInterval"/> ago. It does not wait for the API, and it
    /// does nothing for a person who is recorded.
    /// </summary>
    /// <param name="person">The person a request comes from.</param>
    /// <param name="tokens">Acquires their token.</param>
    /// <param name="scope">The API's delegated scope.</param>
    internal async Task RecordIfDueAsync(ClaimsPrincipal person, ITokenAcquisition tokens, string scope)
    {
        if (person.GetObjectId() is { } id
            && _due.TryGetValue(id, out var due)
            && clock.GetUtcNow() >= due
            && _due.TryUpdate(id, UnderWay, due))
        {
            await StartAsync(id, person, tokens, scope).ConfigureAwait(false);
        }
    }



    /// <summary>
    /// Acquires the token while the request that owns <paramref name="tokens"/> is there, then starts the
    /// call, which needs neither.
    /// </summary>
    /// <returns>The call under way; it never fails.</returns>
    private async Task<Task> StartAsync(string id, ClaimsPrincipal person, ITokenAcquisition tokens, string scope)
    {
        try
        {
            var token = await tokens
                .GetAccessTokenForUserAsync([scope], user: person)
                .ConfigureAwait(false);

            return CallAsync(id, token);
        }
#pragma warning disable CA1031 // Whatever stops the token stops the record, never the sign-in or the request.
        catch (Exception failure)
#pragma warning restore CA1031
        {
            Failed(id, failure);

            return Task.CompletedTask;
        }
    }



    private async Task CallAsync(string id, string token)
    {
        try
        {
            await ApiClient
                .ApiClient
                .Create(http.CreateClient(WebApi.HttpClientName), new HeldToken(token), clock)
                .Users
                .SignInAsync(stopping)
                .ConfigureAwait(false);

            _due.TryRemove(id, out _);
            log.LogInformation("The API recorded a sign-in.");
        }
#pragma warning disable CA1031 // Nobody awaits a call that outlasts the grace, so every failure ends here.
        catch (Exception failure)
#pragma warning restore CA1031
        {
            Failed(id, failure);
        }
    }



    private void Failed(string id, Exception failure)
    {
        _due[id] = clock.GetUtcNow() + RetryInterval;

        // The exception itself is not logged: its text can name the person or their tenant.
        log.LogWarning
        (
            "A sign-in is not recorded yet ({Reason}); the person's next request after {RetryInterval} tries again.",
            failure is ApiCallException answer ? $"the API answered {(int)answer.Status}" : failure.GetType().Name,
            RetryInterval
        );
    }



    /// <summary>The one token of one call.</summary>
    /// <param name="token">The token.</param>
    private sealed class HeldToken(string token) : ITokenProvider
    {
        /// <inheritdoc />
        public ValueTask<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(token);
        }
    }
}
