using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// The browser's reports of activity through the real handlers (<see cref="EntraSession"/>): they keep the cookie
/// of an open page alive, never past the absolute lifetime, and nothing else the page sends by itself does.
/// </summary>
public sealed class ActivityReportTests
{
    [Fact]
    public async Task Report_when_the_person_works_in_one_open_page_for_an_hour_keeps_their_cookie()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        var page = await OpenAsync(session);

        for (var minute = 0; minute < 60; minute++)
        {
            session.Clock.Advance(TimeSpan.FromMinutes(1));
            Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));
        }

        session.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.OK, await page.LoadAgainAsync());

        // Loading itself again was no use of it.
        session.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Redirect, await page.LoadAgainAsync());
    }



    [Fact]
    public async Task Report_when_the_absolute_lifetime_is_reached_is_refused()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        var page = await OpenAsync(session);

        for (var step = 1; step < 24; step++)
        {
            session.Clock.Advance(TimeSpan.FromMinutes(20));
            Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));
        }

        session.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(HttpStatusCode.Unauthorized, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));
    }



    [Fact]
    public async Task Report_when_it_comes_seconds_after_the_cookie_was_renewed_renews_it_again()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        var page = await OpenAsync(session);

        session.Clock.Advance(TimeSpan.FromSeconds(40));
        Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));

        session.Clock.Advance(TimeSpan.FromSeconds(29 * 60 + 50));
        Assert.Equal(HttpStatusCode.OK, await page.LoadAgainAsync());
    }



    [Fact]
    public async Task Check_when_the_page_asks_whether_the_session_goes_on_says_so_and_adds_nothing()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        var page = await OpenAsync(session);

        session.Clock.Advance(TimeSpan.FromMinutes(29));
        Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Head, SessionActivity.ReportPath));

        session.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(HttpStatusCode.Unauthorized, await page.SendAsync(HttpMethod.Head, SessionActivity.ReportPath));
    }



    [Fact]
    public async Task Report_when_the_session_was_left_idle_does_not_renew_its_cookie()
    {
        await using var session = new EntraSession(_ => ApiAnswers.Recorded());
        var page = await OpenAsync(session);
        Assert.Equal(HttpStatusCode.OK, await page.LoadAgainAsync());
        session
            .Services
            .GetRequiredService<WebSessions>()
            .End(session.Person!, lostToken: false);
        session.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(HttpStatusCode.Unauthorized, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));

        Assert.False(page.WasRenewed);
    }



    [Fact]
    public async Task Report_when_the_sign_in_is_not_recorded_yet_still_asks_the_api_nothing()
    {
        await using var session = new EntraSession(_ => RecordingHttpHandler.Json(HttpStatusCode.InternalServerError, "{}"));
        var page = await OpenAsync(session);
        var before = session.Api.Requests.Count;
        session.Clock.Advance(SignInRecorder.RetryInterval);

        Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Post, SessionActivity.ReportPath));
        Assert.Equal(HttpStatusCode.NoContent, await page.SendAsync(HttpMethod.Head, SessionActivity.ReportPath));

        Assert.Equal(before, session.Api.Requests.Count);
    }



    private static async Task<OpenPage> OpenAsync(EntraSession session)
    {
        await session.SignInAsync("/");

        return new OpenPage(session);
    }



    /// <summary>
    /// A page of the person signed in to <see cref="EntraSession"/>, in a browser that says who makes its
    /// requests, with a cookie made as the host makes it at the sign-in.
    /// </summary>
    private sealed class OpenPage
    {
        private readonly TestServer _server;

        private string _cookie;



        internal OpenPage(EntraSession session)
        {
            _server = (TestServer)session.Services.GetRequiredService<IServer>();
            var options = session
                .Services
                .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(CookieAuthenticationDefaults.AuthenticationScheme);
            var now = session.Clock.GetUtcNow();

            // The scheme the person signed in with, by which the host knows its own tickets.
            var items = new Dictionary<string, string?>(StringComparer.Ordinal) { [".AuthScheme"] = OpenIdConnectDefaults.AuthenticationScheme };
            var ticket = new AuthenticationTicket
            (
                session.Person!,
                new AuthenticationProperties(items) { IssuedUtc = now, ExpiresUtc = now + options.ExpireTimeSpan },
                CookieAuthenticationDefaults.AuthenticationScheme
            );
            _cookie = options.Cookie.Name + "=" + options.TicketDataFormat.Protect(ticket);
        }



        /// <summary>Whether the host has renewed the cookie.</summary>
        internal bool WasRenewed { get; private set; }



        /// <summary>The page loads itself again, as after a lost connection.</summary>
        internal Task<HttpStatusCode> LoadAgainAsync()
        {
            return SendAsync(HttpMethod.Get, "/", "navigate");
        }



        internal async Task<HttpStatusCode> SendAsync(HttpMethod method, string path, string mode = "cors")
        {
            using var client = _server.CreateClient();
            using var request = new HttpRequestMessage(method, new Uri("https://www.example.com" + path));
            request.Headers.Add("Cookie", _cookie);
            request.Headers.Add("Sec-Fetch-Mode", mode);
            if (!string.Equals(mode, "navigate", StringComparison.Ordinal))
            {
                request.Headers.Add("X-Requested-With", "XMLHttpRequest");
            }

            using var answer = await client.SendAsync(request, CancellationToken.None);
            if (answer.Headers.TryGetValues("Set-Cookie", out var written))
            {
                var name = _cookie[.._cookie.IndexOf('=', StringComparison.Ordinal)];
                var renewed = SetCookieHeaderValue
                    .ParseList([.. written])
                    .FirstOrDefault(cookie => cookie.Name.Equals(name, StringComparison.Ordinal));
                if (renewed is not null)
                {
                    WasRenewed = true;
                    _cookie = renewed.Name + "=" + renewed.Value;
                }
            }

            return answer.StatusCode;
        }
    }
}
