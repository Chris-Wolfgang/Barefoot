using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// A whole sign-in through the real handlers (<see cref="EntraSession"/>): the API records it with the
/// token the code was redeemed for, and the session lasts by its idle and absolute lifetimes.
/// </summary>
public sealed class EntraSessionTests
{
    [Fact]
    public async Task SignIn_when_entra_sends_the_person_back_has_the_api_record_them_with_their_token()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());

        var landed = await session.SignInAsync("/searches?tab=mine");

        Assert.Equal("/searches?tab=mine", landed?.OriginalString);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Post, new Uri("https://api.example.com/api/v0/users/me/sign-in"), "Bearer " + EntraSession.ApiToken),
            Assert.Single(session.Api.Requests)
        );
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));
    }



    [Fact]
    public async Task SignIn_when_the_id_token_is_from_another_tenant_signs_nobody_in()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded(), EntraSession.AnotherTenant);

        using var answer = await session.ReturnFromEntraAsync("/");

        Assert.NotEqual(HttpStatusCode.Redirect, answer.StatusCode);
        Assert.Null(session.Person);
        Assert.Empty(session.Api.Requests);
        Assert.Equal(HttpStatusCode.Redirect, await StatusAsync(session));
    }



    [Fact]
    public async Task SignIn_when_the_api_fails_lets_the_person_in_and_a_later_request_records_them()
    {
        var up = new StrongBox<bool>();
        await using var session = new EntraSession(_ => up.Value ? ApiAnswers.Recorded() : RecordingHttpHandler.Json(HttpStatusCode.InternalServerError, "{}"));
        await session.SignInAsync("/");

        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));
        Assert.Single(session.Api.Requests);

        up.Value = true;
        session.Clock.Advance(SignInRecorder.RetryInterval);
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));
        Assert.Equal(2, session.Api.Requests.Count);
    }



    [Fact]
    public async Task Session_when_the_person_stays_busy_slides_past_the_idle_lifetime_and_ends_at_the_absolute_one()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await session.SignInAsync("/");

        // 8 hours in steps of 20 minutes: each request is within the 30 idle minutes of the one before.
        for (var step = 1; step < 24; step++)
        {
            session.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));
        }

        session.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.Redirect, await StatusAsync(session));
    }



    [Fact]
    public async Task Session_when_no_request_comes_for_the_idle_lifetime_ends()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        await session.SignInAsync("/");
        session.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));

        // The request at five minutes renewed the cookie, although less than half its lifetime had passed.
        session.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, await StatusAsync(session));

        session.Clock.Advance(TimeSpan.FromMinutes(31));
        Assert.Equal(HttpStatusCode.Redirect, await StatusAsync(session));
    }



    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RecordSignIns_when_an_earlier_handler_ended_the_sign_in_records_nobody(bool handled)
    {
        var options = new OpenIdConnectOptions();
        options.Events.OnTicketReceived = context =>
        {
            if (handled)
            {
                context.HandleResponse();
            }
            else
            {
                context.Principal = null;
            }

            return Task.CompletedTask;
        };

        // Reaching the recorder would fail: there is none, and the request has no services.
        WebSessionServices.RecordSignIns(options, null!, EntraSession.Scope);
        var received = new TicketReceivedContext
        (
            new DefaultHttpContext(),
            new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler)),
            options,
            new AuthenticationTicket(new ClaimsPrincipal(), OpenIdConnectDefaults.AuthenticationScheme)
        );

        Assert.Null(await Record.ExceptionAsync(() => options.Events.OnTicketReceived(received)));
    }



    private static async Task<HttpStatusCode> StatusAsync(EntraSession session)
    {
        using var answer = await session.GetAsync("/");

        return answer.StatusCode;
    }
}
