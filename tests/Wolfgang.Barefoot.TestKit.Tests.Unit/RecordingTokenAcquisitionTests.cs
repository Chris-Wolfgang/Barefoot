using System.Security.Claims;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;

namespace Wolfgang.Barefoot.TestKit.Tests.Unit;

public sealed class RecordingTokenAcquisitionTests
{
    [Fact]
    public async Task GetAccessTokenForUserAsync_when_asked_hands_out_the_token_and_records_the_request()
    {
        var tokens = new RecordingTokenAcquisition("the-token");
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim("name", "Ada")], "test"));
        using var cancellation = new CancellationTokenSource();

        var token = await tokens.GetAccessTokenForUserAsync(["api://api/scope"], null, user: user, tokenAcquisitionOptions: new TokenAcquisitionOptions { CancellationToken = cancellation.Token });

        Assert.Equal("the-token", token);
        Assert.Equal(["api://api/scope"], tokens.Scopes);
        Assert.Same(user, tokens.User);
        Assert.Equal(cancellation.Token, tokens.CancellationToken);
    }



    [Fact]
    public async Task GetAccessTokenForUserAsync_when_given_no_options_records_no_cancellation()
    {
        var tokens = new RecordingTokenAcquisition("the-token");

        await tokens.GetAccessTokenForUserAsync(["scope"], null);

        Assert.Equal(CancellationToken.None, tokens.CancellationToken);
        Assert.Null(tokens.User);
    }



    [Fact]
    public async Task GetAccessTokenForUserAsync_when_given_a_refusal_records_the_request_and_throws_it()
    {
        var refusal = new InvalidOperationException("refused");
        var tokens = new RecordingTokenAcquisition("the-token") { Refusal = refusal };

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => tokens.GetAccessTokenForUserAsync(["scope"], null));

        Assert.Same(refusal, thrown);
        Assert.Equal(["scope"], tokens.Scopes);
    }



    [Fact]
    public void Scopes_when_nothing_was_asked_for_is_empty()
    {
        var tokens = new RecordingTokenAcquisition("the-token");

        Assert.Empty(tokens.Scopes);
    }



    [Fact]
    public async Task GetAccessTokenForUserAsync_when_given_no_scopes_throws()
    {
        var tokens = new RecordingTokenAcquisition("the-token");

        var thrown = await Assert.ThrowsAsync<ArgumentNullException>(() => tokens.GetAccessTokenForUserAsync(null!, null));

        Assert.Equal("scopes", thrown.ParamName);
    }



    [Fact]
    public async Task Others_when_called_are_not_supported()
    {
        var tokens = new RecordingTokenAcquisition("the-token");
        var refusal = new MsalUiRequiredException("code", "message");

        await Assert.ThrowsAsync<NotSupportedException>(() => tokens.GetAuthenticationResultForUserAsync(["scope"], null));
        await Assert.ThrowsAsync<NotSupportedException>(() => tokens.GetAccessTokenForAppAsync("scope", null));
        await Assert.ThrowsAsync<NotSupportedException>(() => tokens.GetAuthenticationResultForAppAsync("scope", null));
        await Assert.ThrowsAsync<NotSupportedException>(() => tokens.ReplyForbiddenWithWwwAuthenticateHeaderAsync(["scope"], refusal));
        Assert.Throws<NotSupportedException>(() => tokens.ReplyForbiddenWithWwwAuthenticateHeader(["scope"], refusal, null));
        Assert.Throws<NotSupportedException>(() => tokens.GetEffectiveAuthenticationScheme(null));
    }
}
