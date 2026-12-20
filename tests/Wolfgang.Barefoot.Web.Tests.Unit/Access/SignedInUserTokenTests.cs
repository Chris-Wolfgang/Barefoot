using System.Net;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="SignedInUserToken"/>: the API client sends the signed-in person's token, acquired on the
/// server for the API's scope, as <c>Authorization: Bearer</c> (ADR 0005).
/// </summary>
public sealed class SignedInUserTokenTests : BunitContext
{
    private const string Scope = "api://barefoot-api/access_as_user";

    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task GetTokenAsync_when_someone_is_signed_in_asks_for_their_token_on_the_scope()
    {
        var tokens = new RecordingTokenAcquisition("the-token");
        using var cancellation = new CancellationTokenSource();

        var token = await SignedInAs("Ada Lovelace", tokens).GetTokenAsync(cancellation.Token);

        Assert.Equal("the-token", token);
        Assert.Equal([Scope], tokens.Scopes);
        Assert.Equal("Ada Lovelace", tokens.User?.Identity?.Name);
        Assert.Equal(cancellation.Token, tokens.CancellationToken);
    }



    [Fact]
    public async Task ApiClient_when_a_call_needs_a_caller_sends_the_token_as_bearer()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, "[]"));
        using var http = handler.Client(Root);
        var client = ApiClient.ApiClient.Create(http, SignedInAs("Ada Lovelace", new RecordingTokenAcquisition("the-token")), TestClock.Create());

        await client.Settings.ListAsync(CancellationToken.None);

        Assert.Equal("Bearer the-token", Assert.Single(handler.Requests).Authorization);
    }



    private SignedInUserToken SignedInAs(string name, RecordingTokenAcquisition tokens)
    {
        AddAuthorization().SetAuthorized(name);

        return new SignedInUserToken(Services.GetRequiredService<AuthenticationStateProvider>(), tokens, Scope);
    }
}
