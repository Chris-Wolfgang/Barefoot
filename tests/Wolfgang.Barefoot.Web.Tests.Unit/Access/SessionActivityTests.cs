using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="SessionActivity"/> in <see cref="WebSessions"/>: a session lasts for the idle lifetime from its last
/// use, use after that does not bring it back, and only what the person does is use.
/// </summary>
public sealed class SessionActivityTests
{
    private static readonly TimeSpan OneTick = TimeSpan.FromTicks(1);

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly WebSessions _sessions;



    public SessionActivityTests()
    {
        _sessions = SessionsOf(idleMinutes: 30);
    }



    [Fact]
    public void IsOver_when_the_session_is_not_used_for_the_idle_lifetime_becomes_true()
    {
        var person = SignIn();
        Assert.False(_sessions.IsOver(person));

        _clock.Advance(TimeSpan.FromMinutes(30) - OneTick);
        Assert.False(_sessions.IsOver(person));
        Assert.Equal(OneTick, _sessions.Activity.LeftOf(person));

        _clock.Advance(OneTick);
        Assert.True(_sessions.IsOver(person));
        Assert.False(_sessions.HasEnded(person));
    }



    [Fact]
    public void Touch_when_the_session_goes_on_gives_it_the_whole_idle_lifetime_again()
    {
        var person = SignIn();
        var other = SignIn();
        Assert.False(_sessions.IsOver(person));
        Assert.False(_sessions.IsOver(other));
        _clock.Advance(TimeSpan.FromMinutes(20));

        Assert.True(_sessions.Touch(person));

        Assert.Equal(TimeSpan.FromMinutes(30), _sessions.Activity.LeftOf(person));
        Assert.Equal(TimeSpan.FromMinutes(10), _sessions.Activity.LeftOf(other));
    }



    [Fact]
    public void Touch_when_the_session_was_left_idle_does_not_bring_it_back()
    {
        var person = SignIn();
        Assert.False(_sessions.IsOver(person));
        _clock.Advance(TimeSpan.FromMinutes(30));

        Assert.False(_sessions.Touch(person));

        Assert.True(_sessions.IsOver(person));
        Assert.Equal(TimeSpan.Zero, _sessions.Activity.LeftOf(person));
    }



    [Fact]
    public void Touch_when_the_session_was_ended_or_is_past_its_absolute_end_is_refused()
    {
        var ended = SignIn();
        _sessions.End(ended, lostToken: false);
        Assert.False(_sessions.Touch(ended));

        var busy = SignIn();
        for (var use = 1; use < 24; use++)
        {
            _clock.Advance(TimeSpan.FromMinutes(20));
            Assert.True(_sessions.Touch(busy));
        }

        _clock.Advance(TimeSpan.FromMinutes(20));
        Assert.False(_sessions.Touch(busy));
    }



    [Fact]
    public void Record_when_a_session_is_past_its_absolute_end_forgets_its_use()
    {
        _sessions.Activity.Record(SignIn());
        _clock.Advance(TimeSpan.FromHours(8) - OneTick);
        _sessions.Activity.Record(SignIn());
        Assert.Equal(2, _sessions.Activity.Count);

        _clock.Advance(OneTick);
        _sessions.Activity.Record(SignIn());

        Assert.Equal(2, _sessions.Activity.Count);
    }



    [Fact]
    public void Record_when_the_person_has_no_session_remembers_nothing()
    {
        var nobody = new ClaimsPrincipal(new ClaimsIdentity("test"));

        _sessions.Activity.Record(nobody);

        Assert.Equal(0, _sessions.Activity.Count);
        Assert.Equal(TimeSpan.Zero, _sessions.Activity.LeftOf(nobody));
    }



    [Theory]
    [InlineData(30, 120, 60)]
    [InlineData(4, 120, 60)]
    [InlineData(2, 60, 30)]
    [InlineData(1, 30, 15)]
    public void Warning_when_the_idle_lifetime_is_short_is_shorter_and_so_is_the_time_between_reports(int idleMinutes, int warningSeconds, int reportSeconds)
    {
        var activity = SessionsOf(idleMinutes).Activity;

        Assert.Equal(TimeSpan.FromMinutes(idleMinutes), activity.Idle);
        Assert.Equal(TimeSpan.FromSeconds(warningSeconds), activity.Warning);
        Assert.Equal(TimeSpan.FromSeconds(reportSeconds), activity.ReportInterval);
        Assert.Same(_clock, activity.Clock);
    }



    [Theory]
    [InlineData("POST", "/authentication/activity", "cors", null, true)]
    [InlineData("HEAD", "/authentication/activity", "cors", null, false)]
    [InlineData("HEAD", "/authentication/activity", null, null, false)]
    [InlineData("GET", "/searches", "navigate", "?1", true)]
    [InlineData("GET", "/searches", "navigate", null, false)]
    [InlineData("GET", "/app.css", "no-cors", null, false)]
    [InlineData("GET", "/_blazor", "websocket", null, false)]
    [InlineData("GET", "/searches", null, null, true)]
    [InlineData("GET", "/_blazor", null, null, false)]
    [InlineData("POST", "/_blazor/negotiate", null, null, false)]
    public void IsByPerson_when_a_request_comes_says_whether_the_person_made_it(string method, string path, string? mode, string? user, bool expected)
    {
        var request = new DefaultHttpContext().Request;
        request.Method = method;
        request.Path = path;
        if (mode is not null)
        {
            request.Headers["Sec-Fetch-Mode"] = mode;
        }

        if (user is not null)
        {
            request.Headers["Sec-Fetch-User"] = user;
        }

        Assert.Equal(expected, SessionActivity.IsByPerson(request));
    }



    private WebSessions SessionsOf(int idleMinutes)
    {
        return new WebSessions(new SessionLifetimeOptions { IdleMinutes = idleMinutes }, _clock, new RecordingLogger());
    }



    private ClaimsPrincipal SignIn()
    {
        var person = new ClaimsPrincipal(new ClaimsIdentity("test"));
        WebSession.Begin(person, _clock.GetUtcNow());

        return person;
    }
}
