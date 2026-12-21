using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="WebSession"/>: the cookie slides by the idle lifetime, ends by the absolute one counted from
/// the sign-in, and keeps the handlers it had.
/// </summary>
public sealed class WebSessionTests
{
    private static readonly SessionLifetimeOptions Lifetimes = new() { AbsoluteHours = 2, IdleMinutes = 20 };

    private static readonly AuthenticationScheme Scheme = new(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler));

    private readonly FakeTimeProvider _clock = TestClock.Create();



    [Fact]
    public void ApplyLifetimes_when_called_slides_the_cookie_by_the_idle_lifetime()
    {
        var options = new CookieAuthenticationOptions { SlidingExpiration = false };

        WebSession.ApplyLifetimes(options, Lifetimes, _clock);

        Assert.Equal((TimeSpan.FromMinutes(20), true), (options.ExpireTimeSpan, options.SlidingExpiration));
    }



    [Fact]
    public async Task ApplyLifetimes_when_a_session_reaches_its_absolute_end_rejects_it_before_any_other_check()
    {
        var checks = 0;
        var options = new CookieAuthenticationOptions();
        options.Events.OnValidatePrincipal = _ =>
        {
            checks++;

            return Task.CompletedTask;
        };
        WebSession.ApplyLifetimes(options, Lifetimes, _clock);
        var person = await SignInAsync(options, new ClaimsIdentity("test"));

        _clock.Advance(Lifetimes.Absolute - TimeSpan.FromSeconds(1));
        var last = await ValidateAsync(options, person);
        _clock.Advance(TimeSpan.FromSeconds(1));
        var ended = await ValidateAsync(options, person);

        Assert.Same(person, last.Principal);
        Assert.Null(ended.Principal);
        Assert.Equal(1, checks);
    }



    [Theory]
    [InlineData(null)]
    [InlineData("yesterday")]
    [InlineData("-1")]
    public async Task ApplyLifetimes_when_a_session_does_not_say_when_it_began_rejects_it(string? signedInAt)
    {
        var options = new CookieAuthenticationOptions();
        WebSession.ApplyLifetimes(options, Lifetimes, _clock);
        var claims = signedInAt is null ? [] : new[] { new Claim(WebSession.SignedInAtClaim, signedInAt) };

        var validated = await ValidateAsync(options, new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        Assert.Null(validated.Principal);
    }



    [Fact]
    public async Task ApplyLifetimes_when_a_person_signs_in_replaces_the_instant_and_keeps_the_handler()
    {
        var signedIn = 0;
        var options = new CookieAuthenticationOptions();
        options.Events.OnSigningIn = _ =>
        {
            signedIn++;

            return Task.CompletedTask;
        };
        WebSession.ApplyLifetimes(options, Lifetimes, _clock);

        var person = await SignInAsync(options, new ClaimsIdentity([new Claim(WebSession.SignedInAtClaim, "4000000000")], "test"));

        Assert.Equal("1768392000", Assert.Single(person.FindAll(WebSession.SignedInAtClaim)).Value);
        Assert.Equal(1, signedIn);
    }



    [Theory]
    [InlineData(59, false, false)]
    [InlineData(60, false, true)]
    [InlineData(59, true, true)]
    public async Task ApplyLifetimes_when_a_request_comes_renews_a_cookie_a_minute_old(int ageSeconds, bool already, bool expected)
    {
        var checks = 0;
        var options = new CookieAuthenticationOptions();
        options.Events.OnCheckSlidingExpiration = _ =>
        {
            checks++;

            return Task.CompletedTask;
        };
        WebSession.ApplyLifetimes(options, Lifetimes, _clock);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity("test")), Scheme.Name);
        var context = new CookieSlidingExpirationContext(new DefaultHttpContext(), Scheme, options, ticket, TimeSpan.FromSeconds(ageSeconds), TimeSpan.FromMinutes(19)) { ShouldRenew = already };

        await options.Events.OnCheckSlidingExpiration(context);

        Assert.Equal(expected, context.ShouldRenew);
        Assert.Equal(1, checks);
    }



    [Fact]
    public void Arguments_when_null_are_refused()
    {
        Assert.Throws<ArgumentNullException>(() => WebSession.ApplyLifetimes(null!, Lifetimes, _clock));
        Assert.Throws<ArgumentNullException>(() => WebSession.ApplyLifetimes(new CookieAuthenticationOptions(), null!, _clock));
        Assert.Throws<ArgumentNullException>(() => WebSession.ApplyLifetimes(new CookieAuthenticationOptions(), Lifetimes, null!));
    }



    private static async Task<ClaimsPrincipal> SignInAsync(CookieAuthenticationOptions options, ClaimsIdentity identity)
    {
        var context = new CookieSigningInContext(new DefaultHttpContext(), Scheme, options, new ClaimsPrincipal(identity), new AuthenticationProperties(), new CookieOptions());
        await options.Events.OnSigningIn(context);

        return context.Principal!;
    }



    private static async Task<CookieValidatePrincipalContext> ValidateAsync(CookieAuthenticationOptions options, ClaimsPrincipal person)
    {
        var context = new CookieValidatePrincipalContext(new DefaultHttpContext(), Scheme, options, new AuthenticationTicket(person, Scheme.Name));
        await options.Events.OnValidatePrincipal(context);

        return context;
    }
}
