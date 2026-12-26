using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Layout;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="IdleSignOut"/> in the layout (Barefoot#58): the server signs out a page nobody uses, with a
/// warning first, whatever the browser does; all open pages of a session go together.
/// </summary>
public sealed class IdleSignOutTests : ShellContext
{
    private const string Page = "The page";

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long a render may take to show on a busy machine: every wait here allows it, and a clock step is given
    /// it before the next is taken. A next step taken too soon moves the clock on a second more than the test means
    /// to, and bUnit's own one-second wait is too short on a busy runner (Barefoot#1045).
    /// </summary>
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly WebSessions _sessions;

    private readonly ClaimsPrincipal _person = new(new ClaimsIdentity("test"));

    private readonly BunitJSModuleInterop _script;



    public IdleSignOutTests()
    {
        _sessions = new WebSessions(new SessionLifetimeOptions(), _clock, new RecordingLogger());
        Services.AddSingleton(_sessions);
        WebSession.Begin(_person, _clock.GetUtcNow());
        AddAuthorization()
            .SetAuthorized("Ada Lovelace")
            .SetClaims([.. _person.Claims]);

        _script = JSInterop.SetupModule(IdleScript.Module);
        foreach (var function in new[] { IdleScript.StartFunction, IdleScript.ReportFunction, IdleScript.OpenFunction, IdleScript.CloseFunction })
        {
            _script
                .SetupVoid(function, _ => true)
                .SetVoidResult();
        }
    }



    [Fact]
    public void Render_when_the_page_opens_shows_it_and_starts_the_script_once()
    {
        var layout = Shell();
        layout.Render(parameters => parameters.Add(shell => shell.Body, "<h1>Another page</h1>"));

        Assert.Equal("Another page", layout.Find("h1").TextContent);
        Assert.Empty(layout.FindAll("dialog"));
        var start = _script.VerifyInvoke(IdleScript.StartFunction);
        Assert.Equal([1_800_000d, 60_000d], start.Arguments);
    }



    [Fact]
    public void Render_when_the_page_is_not_used_for_28_minutes_warns_and_counts_down()
    {
        var layout = Shell();

        _clock.Advance(TimeSpan.FromMinutes(28) - Second);
        Assert.Empty(layout.FindAll("dialog"));

        StepUntil(layout, () => layout.FindAll("dialog").Count == 1);
        var dialog = layout.Find("dialog");

        Assert.Equal("alertdialog", dialog.GetAttribute("role"));
        Assert.True(dialog.HasAttribute("open"));
        Assert.Equal("Are you still there?", layout.Find("#" + dialog.GetAttribute("aria-labelledby")).TextContent);
        Assert.Equal
        (
            "You are about to be signed out because you have not used the site for a while. Anything you have not saved will be lost.",
            layout.Find("#" + dialog.GetAttribute("aria-describedby")).TextContent
        );
        Assert.True(layout.Find("dialog fluent-button").HasAttribute("autofocus"));
        Assert.Equal("2:00", TimeLeft(layout));
        Assert.Equal(Page, layout.Find("h1").TextContent);

        // A step taken before the watch has set its timer shows a second less at the next tick.
        StepUntil(layout, () => !string.Equals(TimeLeft(layout), "2:00", StringComparison.Ordinal));
        Assert.Contains(TimeLeft(layout), new[] { "1:59", "1:58" });

        // It is made modal once, not each second.
        layout.WaitForAssertion(() => _script.VerifyInvoke(IdleScript.OpenFunction, calledTimes: 1), Settle);
    }



    [Fact]
    public void Render_when_the_idle_lifetime_passes_ends_the_session_and_takes_the_page_off_the_screen()
    {
        var navigation = Services.GetRequiredService<BunitNavigationManager>();
        navigation.NavigateTo("searches?tab=mine");
        var address = navigation.Uri;
        var layout = Shell();

        LeaveAlone(layout);

        layout.WaitForAssertion(() => Assert.Equal("Your session has ended. Taking you to the sign-in page…", layout.Find("[role=status]").TextContent), Settle);
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
        Assert.Empty(layout.FindAll("dialog, header, nav"));
        Assert.True(_sessions.HasEnded(_person));
        Assert.False(_sessions.HasLostToken(_person));
        var load = Assert.Single(navigation.History);
        Assert.Equal((address, true), (load.Uri, load.Options.ForceLoad));

        // Should the browser have missed it, the person can still go on.
        layout.Find("fluent-button").Click();
        Assert.NotSame(load, Assert.Single(navigation.History));
    }



    [Fact]
    public void Stay_when_pressed_keeps_the_session_closes_the_warning_and_renews_the_cookie()
    {
        var layout = Shell();
        _clock.Advance(TimeSpan.FromMinutes(28));
        layout.WaitForElement("dialog", Settle);

        layout.Find("dialog fluent-button").Click();

        layout.WaitForAssertion(() => Assert.Empty(layout.FindAll("dialog")), Settle);
        _script.VerifyInvoke(IdleScript.CloseFunction, calledTimes: 1);
        _script.VerifyInvoke(IdleScript.ReportFunction, calledTimes: 1);
        _script.VerifyInvoke(IdleScript.OpenFunction, calledTimes: 1);
        Assert.Equal(TimeSpan.FromMinutes(30), _sessions.Activity.LeftOf(_person));

        // The next warning comes a whole lifetime later, and is made modal again.
        _clock.Advance(TimeSpan.FromMinutes(28) - Second - Second);
        Assert.Empty(layout.FindAll("dialog"));
        StepUntil(layout, () => layout.FindAll("dialog").Count == 1);

        // The script is called after the dialog is drawn, so it may still be on its way.
        layout.WaitForAssertion(() => _script.VerifyInvoke(IdleScript.OpenFunction, calledTimes: 2), Settle);
    }



    [Fact]
    public void Stay_when_the_session_has_just_ended_does_not_bring_it_back()
    {
        var layout = Shell();
        _clock.Advance(TimeSpan.FromMinutes(28));
        layout.WaitForElement("dialog", Settle);
        _sessions.End(_person, lostToken: true);

        layout.Find("dialog fluent-button").Click();
        Assert.Single(layout.FindAll("dialog"));
        _script.VerifyNotInvoke(IdleScript.ReportFunction);

        StepUntil(layout, () => layout.FindAll("[role=status]").Count == 1);

        // Why it had ended stays known: the person goes straight through Entra.
        Assert.True(_sessions.HasLostToken(_person));
    }



    [Fact]
    public void Render_when_another_page_of_the_session_is_used_keeps_this_one_and_takes_its_warning_away()
    {
        var layout = Shell();
        _clock.Advance(TimeSpan.FromMinutes(28));
        layout.WaitForElement("dialog", Settle);

        Assert.True(_sessions.Touch(_person));

        StepUntil(layout, () => layout.FindAll("dialog").Count == 0);
        _script.VerifyInvoke(IdleScript.CloseFunction, calledTimes: 1);
        Assert.Equal(Page, layout.Find("h1").TextContent);
    }



    [Fact]
    public void Render_when_two_pages_are_open_closes_both_at_the_end()
    {
        var first = Shell();
        var second = Shell();

        LeaveAlone(first);

        first.WaitForAssertion(() => Assert.Single(first.FindAll(".idle-ended")), Settle);
        second.WaitForAssertion(() => Assert.Single(second.FindAll(".idle-ended")), Settle);
    }



    [Fact]
    public void Render_when_the_browser_never_answers_still_warns_and_signs_out()
    {
        // Every call into the browser waits for ever: a later setup without a result replaces the one that answers.
        foreach (var function in new[] { IdleScript.StartFunction, IdleScript.OpenFunction })
        {
            _script.SetupVoid(function, _ => true);
        }

        var layout = Shell();

        _clock.Advance(TimeSpan.FromMinutes(28));
        layout.WaitForElement("dialog", Settle);
        LeaveAlone(layout);

        Assert.True(_sessions.HasEnded(_person));
    }



    [Theory]
    [MemberData(nameof(Refusals), DisableDiscoveryEnumeration = true)]
    public void Render_when_the_script_does_not_load_shows_the_warning_without_it(Exception refusal)
    {
        _script
            .SetupVoid(IdleScript.OpenFunction, _ => true)
            .SetException(refusal);
        var layout = Shell();

        _clock.Advance(TimeSpan.FromMinutes(28));

        Assert.True(layout.WaitForElement("dialog", Settle).HasAttribute("open"));
    }



    /// <summary>What a call into the browser fails with when it cannot run the script, is gone, or does not answer in time.</summary>
    public static readonly TheoryData<Exception> Refusals =
    [
        new JSException("no module"),
        new JSDisconnectedException("gone"),
        new OperationCanceledException(),
    ];



    [Fact]
    public async Task Dispose_when_the_page_is_closed_stops_the_watch()
    {
        var layout = Shell();
        await DisposeComponentsAsync();

        _clock.Advance(TimeSpan.FromHours(1));

        Assert.False(_sessions.HasEnded(_person));
        Assert.Empty(Services.GetRequiredService<BunitNavigationManager>().History);
        Assert.True(layout.IsDisposed);
    }



    [Fact]
    public void Render_when_nobody_is_signed_in_shows_the_page_and_watches_nothing()
    {
        AddAuthorization().SetNotAuthorized();

        var layout = Shell();
        _clock.Advance(TimeSpan.FromHours(1));

        Assert.Equal(Page, layout.Find("h1").TextContent);
        _script.VerifyNotInvoke(IdleScript.StartFunction);
    }



    private static string TimeLeft(IRenderedComponent<MainLayout> layout)
    {
        return layout.Find(".idle-left").TextContent;
    }



    /// <summary>Lets the idle lifetime pass, a step at a time, so that each timer is set before the next is due.</summary>
    private void LeaveAlone(IRenderedComponent<MainLayout> page)
    {
        if (page.FindAll("dialog").Count == 0)
        {
            _clock.Advance(TimeSpan.FromMinutes(28));
            page.WaitForElement("dialog", Settle);
        }

        _clock.Advance(TimeSpan.FromMinutes(2) - Second);
        StepUntil(page, () => page.FindAll(".idle-ended").Count == 1);
    }



    /// <summary>
    /// Lets a second pass at a time until <paramref name="holds"/>, a few seconds at most, giving each step up to
    /// <see cref="Settle"/> to show before the next. The watch sets its next timer after it has drawn, so a step
    /// taken before that only moves its next tick later.
    /// </summary>
    private void StepUntil(IRenderedComponent<MainLayout> page, Func<bool> holds)
    {
        var steps = 0;
        do
        {
            _clock.Advance(Second);
            steps++;
        }
        while (!SpinWait.SpinUntil(holds, Settle) && steps < 5);

        Assert.True(holds(), page.Markup);
    }



    private IRenderedComponent<MainLayout> Shell()
    {
        return Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, "<h1>The page</h1>"));
    }

}
