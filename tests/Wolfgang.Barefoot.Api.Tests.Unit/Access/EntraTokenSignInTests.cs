using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Microsoft.IdentityModel.Tokens;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// In <c>Auth:Mode</c> <c>Entra</c> a request is signed in by the Entra token it carries: the person
/// is its <c>oid</c>, their roles its <c>roles</c>, and a token the API cannot trust signs nobody in
/// (ADR 0005; Barefoot#58). The tokens are signed by a key made for the test run.
/// </summary>
[Collection(EntraSignInCollection.Name)]
public sealed class EntraTokenSignInTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly DateTime IssuedAt = EntraTokens.UtcNow().AddMinutes(-5);



    [Fact]
    public async Task Authenticate_when_a_person_s_token_is_valid_signs_them_in_by_oid_with_roles_name_address_and_iat()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create(PersonClaims(AppRoles.Editor, AppRoles.Viewer), IssuedAt);

        var (result, httpContext) = await AuthenticateAsync(app, token);
        var caller = new RequestCaller(new HttpContextAccessor { HttpContext = httpContext });

        Assert.True(result.Succeeded);
        Assert.Equal(Pat, caller.PersonId);
        Assert.Equal([AppRoles.Editor, AppRoles.Viewer], caller.Roles);
        Assert.Equal("Pat Doe", caller.DisplayName);
        Assert.Equal("pat@example.com", caller.Email);
        Assert.Equal("Pat Doe", httpContext.User.Identity?.Name);
        Assert.True(httpContext.User.IsInRole(AppRoles.Editor));
        Assert.Equal
        (
            new DateTimeOffset(IssuedAt).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            httpContext.User.FindFirst(CallerClaims.IssuedAt)?.Value
        );
    }



    [Fact]
    public async Task Authenticate_when_a_service_principal_s_token_is_valid_signs_it_in_with_its_role()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create([new Claim(CallerClaims.ObjectId, Pat.ToString()), new Claim(CallerClaims.Role, AppRoles.Scraper)], IssuedAt);

        var (result, httpContext) = await AuthenticateAsync(app, token);
        var caller = new RequestCaller(new HttpContextAccessor { HttpContext = httpContext });

        Assert.True(result.Succeeded);
        Assert.Equal(Pat, caller.PersonId);
        Assert.Equal([AppRoles.Scraper], caller.Roles);
    }



    [Fact]
    public async Task Authenticate_when_the_token_is_signed_by_another_key_signs_nobody_in()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create(PersonClaims(AppRoles.Admin), IssuedAt, new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)));

        var (result, _) = await AuthenticateAsync(app, token);

        Assert.False(result.Succeeded);
    }



    [Fact]
    public async Task Authenticate_when_the_token_is_for_another_audience_signs_nobody_in()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create(PersonClaims(AppRoles.Admin), IssuedAt, audience: "api://another-app");

        var (result, _) = await AuthenticateAsync(app, token);

        Assert.False(result.Succeeded);
    }



    [Fact]
    public async Task Authenticate_when_the_token_is_from_another_tenant_signs_nobody_in()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create(PersonClaims(AppRoles.Admin), IssuedAt, tenantId: Guid.Parse("70000000-0000-4000-8000-000000000001"));

        var (result, _) = await AuthenticateAsync(app, token);

        Assert.False(result.Succeeded);
        // The handler can hand back the issuer failure alone or wrapped with the other validation attempts.
        var failures = result.Failure is AggregateException all ? all.InnerExceptions.ToList() : [result.Failure!];

        Assert.Contains(failures, failure => failure is SecurityTokenInvalidIssuerException);
    }



    [Fact]
    public async Task Authenticate_when_the_token_has_expired_signs_nobody_in()
    {
        await using var app = EntraTokens.Build();
        var token = EntraTokens.Create(PersonClaims(AppRoles.Admin), EntraTokens.UtcNow().AddHours(-3));

        var (result, _) = await AuthenticateAsync(app, token);

        Assert.False(result.Succeeded);
    }



    [Fact]
    public async Task Authenticate_when_there_is_no_token_signs_nobody_in()
    {
        await using var app = EntraTokens.Build();

        var (result, _) = await AuthenticateAsync(app, null);

        Assert.True(result.None);
    }



    [Fact]
    public async Task Challenge_when_nobody_is_signed_in_answers_a_bare_401_and_never_redirects()
    {
        await using var app = EntraTokens.Build();
        var httpContext = ContextOf(app, null);

        await httpContext.ChallengeAsync();

        Assert.Equal(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
        Assert.False(httpContext.Response.Headers.ContainsKey(HeaderNames.Location));
        Assert.Equal(0, httpContext.Response.Body.Length);
    }



    [Fact]
    public async Task Forbid_when_the_caller_lacks_the_permission_answers_a_bare_403()
    {
        await using var app = EntraTokens.Build();
        var httpContext = ContextOf(app, null);

        await httpContext.ForbidAsync();

        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }



    private static Claim[] PersonClaims(params string[] roles)
    {
        return
        [
            new(CallerClaims.ObjectId, Pat.ToString()),
            new(CallerClaims.Name, "Pat Doe"),
            new(CallerClaims.PreferredUsername, "pat@example.com"),
            .. roles.Select(role => new Claim(CallerClaims.Role, role)),
        ];
    }



    private static async Task<(AuthenticateResult Result, HttpContext HttpContext)> AuthenticateAsync(WebApplication app, string? token)
    {
        var httpContext = ContextOf(app, token);
        var result = await httpContext.AuthenticateAsync();
        if (result.Succeeded)
        {
            httpContext.User = result.Principal;
        }

        return (result, httpContext);
    }



    private static DefaultHttpContext ContextOf(WebApplication app, string? token)
    {
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Response.Body = new MemoryStream();
        if (token is not null)
        {
            httpContext.Request.Headers.Authorization = $"Bearer {token}";
        }

        return httpContext;
    }
}
