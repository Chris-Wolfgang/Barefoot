using System.Security.Claims;
using Bunit;
using Wolfgang.Barefoot.Web.Components.Layout;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="SignedInUser"/>: the header says who is signed in and offers Sign out (Barefoot#58), and
/// says nothing when nobody is.
/// </summary>
public sealed class SignedInUserTests : ShellContext
{
    [Fact]
    public void Render_when_someone_is_signed_in_shows_their_display_name_and_sign_out()
    {
        var authorization = AddAuthorization();
        authorization.SetAuthorized("ada@example.com");
        authorization.SetClaims(new Claim(SignedInUser.NameClaim, "Ada Lovelace"));

        var header = Render<SignedInUser>();

        Assert.Equal("Ada Lovelace", header.Find(".shell-user-name").TextContent);
        var form = header.Find("form");
        Assert.Equal(("post", "authentication/sign-out"), (form.GetAttribute("method"), form.GetAttribute("action")));
        Assert.Equal("Sign out", header.Find("button[type=submit]").TextContent);
    }



    [Fact]
    public void Render_when_the_token_carries_no_display_name_shows_the_user_name()
    {
        AddAuthorization().SetAuthorized("ada@example.com");

        var header = Render<SignedInUser>();

        Assert.Equal("ada@example.com", header.Find(".shell-user-name").TextContent);
    }



    [Fact]
    public void Render_when_nobody_is_signed_in_shows_nothing()
    {
        AddAuthorization().SetNotAuthorized();

        var header = Render<SignedInUser>();

        Assert.Empty(header.FindAll(".shell-user"));
    }



    [Fact]
    public void Render_when_no_sign_in_is_set_up_shows_nothing()
    {
        var header = Render<SignedInUser>();

        Assert.Empty(header.FindAll(".shell-user"));
    }
}
