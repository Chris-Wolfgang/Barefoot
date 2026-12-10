using System.Collections;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Api.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// The caller is read from the signed-in user's <c>oid</c> and <c>roles</c> claims (ADR 0005).
/// </summary>
public sealed class RequestCallerTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");



    [Fact]
    public void Properties_when_the_user_has_the_claims_give_the_person_and_the_roles()
    {
        var caller = CallerOf(new Claim("oid", Pat.ToString()), new Claim("roles", "Editor"), new Claim("roles", "Viewer"));

        Assert.Equal(Pat, caller.PersonId);
        Assert.Equal(["Editor", "Viewer"], caller.Roles);
        Assert.Equal(2, caller.Roles.Count);
    }



    [Fact]
    public void Roles_when_read_without_its_element_type_gives_the_same_roles()
    {
        IEnumerable roles = CallerOf(new Claim("roles", "Editor")).Roles;

        var seen = new List<object>();
        foreach (var role in roles)
        {
            seen.Add(role);
        }

        Assert.Equal(["Editor"], seen);
    }



    [Fact]
    public void Properties_when_nobody_is_signed_in_give_no_person_and_no_role()
    {
        var caller = CallerOf();

        Assert.Null(caller.PersonId);
        Assert.Empty(caller.Roles);
    }



    [Fact]
    public void Properties_when_there_is_no_request_give_no_person_and_no_role()
    {
        var caller = new RequestCaller(new HttpContextAccessor());

        Assert.Null(caller.PersonId);
        Assert.Empty(caller.Roles);
        Assert.Equal(0, caller.Roles.Count);
    }



    [Fact]
    public void PersonId_when_the_oid_is_not_a_guid_is_null()
    {
        Assert.Null(CallerOf(new Claim("oid", "pat@example.com")).PersonId);
    }



    [Fact]
    public void Constructor_when_the_accessor_is_missing_throws()
    {
        Assert.Throws<ArgumentNullException>("accessor", () => new RequestCaller(null!));
    }



    [Fact]
    public void Identity_when_the_user_has_a_name_and_an_email_gives_them()
    {
        var caller = CallerOf(new Claim("name", "Pat Example"), new Claim("email", "pat@example.com"), new Claim("preferred_username", "pat@guest.example"));

        Assert.Equal("Pat Example", caller.DisplayName);
        Assert.Equal("pat@example.com", caller.Email);
    }



    [Fact]
    public void Email_when_the_user_has_no_email_claim_is_the_preferred_username()
    {
        Assert.Equal("pat@guest.example", CallerOf(new Claim("preferred_username", "pat@guest.example")).Email);
    }



    [Fact]
    public void Identity_when_nobody_is_signed_in_or_there_is_no_request_gives_nothing()
    {
        var signedOut = CallerOf();
        var outside = new RequestCaller(new HttpContextAccessor());

        Assert.Null(signedOut.DisplayName);
        Assert.Null(signedOut.Email);
        Assert.Null(outside.DisplayName);
        Assert.Null(outside.Email);
    }



    private static RequestCaller CallerOf(params Claim[] claims)
    {
        var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims)) };

        return new RequestCaller(new HttpContextAccessor { HttpContext = httpContext });
    }
}
