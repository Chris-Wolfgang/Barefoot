using System.Net;
using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// What an ended session can still do: nothing. Its cookie is refused although the token cache still holds
/// the person, signing in again starts another session at the same address, and its circuit gets no token.
/// </summary>
public sealed class EndedSessionTests : BunitContext
{
    [Fact]
    public async Task Get_when_the_session_was_ended_sends_the_person_to_sign_in_once_and_back()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await session.SignInAsync("/");
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));

        session
            .Services
            .GetRequiredService<WebSessions>()
            .End(session.Person!, lostToken: false);

        // The ended cookie is refused, and stays refused however often it is sent.
        Assert.Equal("https://www.example.com/sign-in", await SentToAsync(session));
        Assert.Equal("https://www.example.com/sign-in", await SentToAsync(session));

        var landed = await session.SignInAsync("/searches?tab=mine");
        Assert.Equal("/searches?tab=mine", landed?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));
    }



    [Fact]
    public async Task Get_when_the_ended_session_only_lost_its_token_goes_straight_to_entra()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await session.SignInAsync("/");

        session
            .Services
            .GetRequiredService<WebSessions>()
            .End(session.Person!, lostToken: true);

        Assert.Equal("https://login.example.com/authorize", await SentToAsync(session));
    }



    [Fact]
    public async Task GetTokenAsync_when_the_session_is_over_acquires_nothing()
    {
        var clock = TestClock.Create();
        var sessions = new WebSessions(new SessionLifetimeOptions(), clock, new RecordingLogger());
        var person = new ClaimsPrincipal(new ClaimsIdentity("test"));
        WebSession.Begin(person, clock.GetUtcNow());
        AddAuthorization()
            .SetAuthorized("Ada Lovelace")
            .SetClaims([.. person.Claims]);
        var tokens = new RecordingTokenAcquisition("the-token");
        var token = new SignedInUserToken(Services.GetRequiredService<AuthenticationStateProvider>(), tokens, EntraSession.Scope, sessions);
        Assert.Equal("the-token", await token.GetTokenAsync(CancellationToken.None));

        clock.Advance(TimeSpan.FromHours(8));
        var refused = new RecordingTokenAcquisition("the-token");
        var late = new SignedInUserToken(Services.GetRequiredService<AuthenticationStateProvider>(), refused, EntraSession.Scope, sessions);

        var refusal = await Assert.ThrowsAsync<SessionOverException>(async () => await late.GetTokenAsync(CancellationToken.None));
        Assert.Equal("The session is over; sign in again.", refusal.Message);
        Assert.Null(refused.User);
    }



    private static async Task<string?> SentToAsync(EntraSession session)
    {
        using var answer = await session.GetAsync("/");

        return answer
            .Headers
            .Location?
            .GetLeftPart(UriPartial.Path);
    }



    private static async Task<HttpStatusCode> StatusAsync(EntraSession session)
    {
        using var answer = await session.GetAsync("/");

        return answer.StatusCode;
    }
}
