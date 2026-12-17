using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// A token issued before the caller's <i>sessions valid after</i> instant is <c>401</c> (ADR 0005),
/// with made-up claims standing in for an Entra token, and the instant read through the real
/// <see cref="CachedSessionValidity"/> over a store in memory.
/// </summary>
public sealed class SessionGateTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    /// <summary>When an Admin signed Pat out: half a second into a whole second.</summary>
    private static readonly DateTimeOffset SignedOut = TestClock.DefaultStart.AddMinutes(-5).AddMilliseconds(500);

    private static readonly long SignedOutSecond = SignedOut.ToUnixTimeSeconds();

    private readonly InMemoryUserStore _store = new();

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly SessionGate _gate = new();



    [Fact]
    public async Task InvokeAsync_when_given_no_context_throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>("context", async () => await _gate.InvokeAsync(null!, _ => ValueTask.FromResult<object?>(null)));
    }



    [Fact]
    public async Task InvokeAsync_when_given_no_next_throws()
    {
        var context = ContextOf(new ClaimsPrincipal(), Services());

        await Assert.ThrowsAsync<ArgumentNullException>("next", async () => await _gate.InvokeAsync(context, null!));
    }



    [Fact]
    public async Task InvokeAsync_when_nobody_is_signed_in_calls_the_endpoint_without_reading_a_row()
    {
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity([new Claim(CallerClaims.ObjectId, Pat.ToString())]));

        // No services at all: a read of the row would fail to find the reader.
        Assert.Equal("called", await CallAsync(ContextOf(anonymous, new ServiceCollection().BuildServiceProvider())));
    }



    [Fact]
    public async Task InvokeAsync_when_the_caller_has_no_object_id_calls_the_endpoint_without_reading_a_row()
    {
        var servicePrincipal = Signed([new Claim(CallerClaims.IssuedAt, "0")]);

        Assert.Equal("called", await CallAsync(ContextOf(servicePrincipal, new ServiceCollection().BuildServiceProvider())));
    }



    [Fact]
    public async Task InvokeAsync_when_nobody_signed_the_person_out_calls_the_endpoint()
    {
        _store.Put(PatWith(null));

        Assert.Equal("called", await CallAsync(ContextOf(PatIssuedAt("0"), Services())));
    }



    [Fact]
    public async Task InvokeAsync_when_the_token_is_from_a_later_second_calls_the_endpoint()
    {
        _store.Put(PatWith(SignedOut));

        Assert.Equal("called", await CallAsync(ContextOf(PatIssuedAt((SignedOutSecond + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)), Services())));
    }



    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-3600)]
    public async Task InvokeAsync_when_the_token_is_from_the_second_of_the_sign_out_or_before_throws_401_not_signed_in(long seconds)
    {
        _store.Put(PatWith(SignedOut));
        var context = ContextOf(PatIssuedAt((SignedOutSecond + seconds).ToString(System.Globalization.CultureInfo.InvariantCulture)), Services());

        await AssertRefusedAsync(context);
    }



    [Fact]
    public async Task InvokeAsync_when_the_sign_in_carries_no_iat_calls_the_endpoint_without_reading_a_row()
    {
        // The local sign-in carries none; no services at all, so a read of the row would fail.
        Assert.Equal("called", await CallAsync(ContextOf(PatIssuedAt(null), new ServiceCollection().BuildServiceProvider())));
    }



    [Theory]
    [InlineData("")]
    [InlineData("soon")]
    [InlineData("-5")]
    [InlineData("1.5e9")]
    public async Task InvokeAsync_when_the_iat_is_not_whole_seconds_and_the_person_was_signed_out_throws_401_not_signed_in(string iat)
    {
        _store.Put(PatWith(SignedOut));

        await AssertRefusedAsync(ContextOf(PatIssuedAt(iat), Services()));
    }



    [Fact]
    public async Task InvokeAsync_when_the_sign_out_is_newer_than_the_cache_lets_the_old_token_through_until_the_cache_expires()
    {
        _store.Put(PatWith(null));
        var services = Services();
        var token = PatIssuedAt(SignedOutSecond.ToString(System.Globalization.CultureInfo.InvariantCulture));
        await CallAsync(ContextOf(token, services));

        _store.Put(PatWith(SignedOut));

        Assert.Equal("called", await CallAsync(ContextOf(token, services)));

        _clock.Advance(SessionCache.Lifetime);

        await AssertRefusedAsync(ContextOf(token, services));
    }



    private static async Task AssertRefusedAsync(EndpointFilterInvocationContext context)
    {
        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(async () => await CallAsync(context));

        Assert.Equal(GeneralErrors.NotSignedIn, thrown.Code);
    }



    private static async Task<object?> CallAsync(EndpointFilterInvocationContext context)
    {
        return await new SessionGate().InvokeAsync(context, _ => ValueTask.FromResult<object?>("called"));
    }



    private static EndpointFilterInvocationContext ContextOf(ClaimsPrincipal user, IServiceProvider services)
    {
        var httpContext = new DefaultHttpContext { User = user, RequestServices = services };

        return EndpointFilterInvocationContext.Create(httpContext);
    }



    private IServiceProvider Services()
    {
        var cache = new SessionCache();

        return new ServiceCollection()
            .AddScoped<ISessionValidity>(_ => new CachedSessionValidity(cache, _store, _clock))
            .BuildServiceProvider();
    }



    private static ClaimsPrincipal PatIssuedAt(string? iat)
    {
        List<Claim> claims = [new(CallerClaims.ObjectId, Pat.ToString())];
        if (iat is not null)
        {
            claims.Add(new Claim(CallerClaims.IssuedAt, iat));
        }

        return Signed(claims);
    }



    private static ClaimsPrincipal Signed(IEnumerable<Claim> claims)
    {
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "made-up", CallerClaims.ObjectId, CallerClaims.Role));
    }



    private static StoredUser PatWith(DateTimeOffset? sessionsValidAfterUtc)
    {
        return new StoredUser
        {
            Oid = Pat,
            DisplayName = "Pat Example",
            Email = "pat@example.com",
            Role = UserRole.Editor,
            LastSeenUtc = TestClock.DefaultStart,
            DefaultAdultCount = 2,
            DefaultChildCount = 0,
            DefaultInfantCount = 0,
            SessionsValidAfterUtc = sessionsValidAfterUtc,
            Version = 1,
            ActiveSearchCount = 0,
        };
    }
}
