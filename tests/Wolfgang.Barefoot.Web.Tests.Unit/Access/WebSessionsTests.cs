using System.Globalization;
using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Access;

/// <summary>
/// <see cref="WebSessions"/>: a session ended on the server stays ended, another one of the same person is
/// not touched, and one that has just begun is not replaced by itself.
/// </summary>
public sealed class WebSessionsTests
{
    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly RecordingLogger _log = new();

    private readonly WebSessions _sessions;



    public WebSessionsTests()
    {
        _sessions = new WebSessions(new SessionLifetimeOptions { AbsoluteHours = 2 }, _clock, _log);
    }



    [Fact]
    public void End_when_called_ends_that_session_and_no_other_of_the_person()
    {
        var first = SignIn();
        var second = SignIn();

        _sessions.End(first, lostToken: false);

        Assert.True(_sessions.HasEnded(first));
        Assert.True(_sessions.IsOver(first));
        Assert.False(_sessions.HasEnded(second));
        Assert.False(_sessions.IsOver(second));
        Assert.Equal(new LogEntry(LogLevel.Information, "A session was ended; its person is sent to sign in again.", null), Assert.Single(_log.Entries));
    }



    [Fact]
    public void End_when_an_earlier_ended_session_is_past_its_absolute_end_forgets_it()
    {
        _sessions.End(SignIn(), lostToken: false);

        _clock.Advance(TimeSpan.FromHours(2) - TimeSpan.FromTicks(1));
        _sessions.End(SignIn(), lostToken: false);
        Assert.Equal(2, _sessions.EndedCount);

        _clock.Advance(TimeSpan.FromTicks(1));
        _sessions.End(SignIn(), lostToken: false);
        Assert.Equal(2, _sessions.EndedCount);
    }



    [Fact]
    public void End_when_the_person_has_no_session_id_remembers_nothing_and_takes_it_as_ended()
    {
        var person = new ClaimsPrincipal(new ClaimsIdentity("test"));

        _sessions.End(person, lostToken: true);

        Assert.Equal(0, _sessions.EndedCount);
        Assert.Empty(_log.Entries);
        Assert.True(_sessions.HasEnded(person));
        Assert.False(_sessions.HasLostToken(person));
    }



    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HasLostToken_when_a_session_is_ended_says_whether_that_was_why(bool lostToken)
    {
        var person = SignIn();
        Assert.False(_sessions.HasLostToken(person));

        _sessions.End(person, lostToken);

        Assert.Equal(lostToken, _sessions.HasLostToken(person));
    }



    [Fact]
    public void IsOver_when_the_absolute_lifetime_has_passed_is_true_without_an_end()
    {
        var person = SignIn();

        _clock.Advance(TimeSpan.FromHours(2));

        Assert.True(_sessions.IsOver(person));
        Assert.False(_sessions.HasEnded(person));
    }



    [Theory]
    [InlineData(299, false)]
    [InlineData(300, true)]
    public void CanBeReplaced_when_the_session_is_five_minutes_old_becomes_true(int ageSeconds, bool expected)
    {
        var person = SignIn();

        _clock.Advance(TimeSpan.FromSeconds(ageSeconds));

        Assert.Equal(expected, _sessions.CanBeReplaced(person));
    }



    [Fact]
    public void CanBeReplaced_when_the_session_does_not_say_when_it_began_is_false()
    {
        Assert.False(_sessions.CanBeReplaced(new ClaimsPrincipal(new ClaimsIdentity("test"))));
    }



    [Fact]
    public void Begin_when_a_person_signs_in_again_gives_the_session_another_id()
    {
        var person = SignIn();
        var id = Assert.Single(person.FindAll(WebSession.IdClaim)).Value;

        WebSession.Begin(person, _clock.GetUtcNow());

        Assert.NotEqual(id, Assert.Single(person.FindAll(WebSession.IdClaim)).Value);
        Assert.Equal(_clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture), Assert.Single(person.FindAll(WebSession.SignedInAtClaim)).Value);
    }



    private ClaimsPrincipal SignIn()
    {
        var person = new ClaimsPrincipal(new ClaimsIdentity("test"));
        WebSession.Begin(person, _clock.GetUtcNow());

        return person;
    }
}
