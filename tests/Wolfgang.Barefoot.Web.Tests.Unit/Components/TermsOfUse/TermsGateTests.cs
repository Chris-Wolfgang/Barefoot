using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Layout;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.TermsOfUse;

/// <summary>
/// <see cref="TermsGate"/> in the layout (Barefoot#59): no page before the person has accepted the terms in
/// force, whatever the API answers, and one question to it per circuit.
/// </summary>
public sealed class TermsGateTests : ShellContext
{
    private const string Page = "The page";

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly RecordingHttpHandler _handler;

    /// <summary>What the API answers a call now, by its method and the end of its path; a test changes it as it goes.</summary>
    private Func<string, HttpResponseMessage> _answer = _ => Person(accepted: false);



    public TermsGateTests()
    {
        _handler = new RecordingHttpHandler(request => _answer(CallOf(request.Method, request.RequestUri!)));

        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddScoped(_ => ApiClient.ApiClient.Create(_handler.Client(new Uri("https://api.example.com/")), new FixedTokenProvider("token"), _clock));
        Services.AddScoped<TermsAcceptance>();
        AddAuthorization().SetAuthorized("ada@example.com");
    }



    [Fact]
    public void Render_when_the_terms_are_accepted_shows_the_page_and_asks_once_per_circuit()
    {
        _answer = _ => Person(accepted: true);

        var layout = Shell();
        layout.Render(parameters => parameters.Add(shell => shell.Body, "<h1>Another page</h1>"));

        // Another layout in the same circuit: it still knows.
        var again = Shell();

        Assert.Contains("Another page", layout.Markup, StringComparison.Ordinal);
        Assert.Equal(Page, again.Find("h1").TextContent);
        Assert.Empty(layout.FindAll("dialog"));
        Assert.Equal(["GET me"], Calls());
        Assert.DoesNotContain(JSInterop.Invocations, call => call.Arguments.Contains(TermsScript.Module));
    }



    [Fact]
    public void Render_when_the_terms_are_not_accepted_shows_them_in_the_pages_place()
    {
        var layout = Shell();

        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
        var dialog = layout.Find("dialog");
        Assert.Equal("Before you start", layout.Find("#" + dialog.GetAttribute("aria-labelledby")).TextContent);
        Assert.True(layout.Find("#terms-title").HasAttribute("autofocus"));
        Assert.True(dialog.HasAttribute("open"));
        Assert.Equal("none", dialog.GetAttribute("closedby"));
        Assert.Contains("Prices are not quotes.", dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains(TermsText.Edition, dialog.TextContent, StringComparison.Ordinal);
        Assert.Contains(JSInterop.Invocations, call => call.Arguments.Contains(TermsScript.Module));
    }



    [Fact]
    public void Continue_when_the_box_is_not_ticked_is_disabled_and_accepts_nothing()
    {
        var layout = Shell();

        Assert.True(Button(layout, "Continue").HasAttribute("disabled"));
        Tick(layout, value: true);
        Assert.False(Button(layout, "Continue").HasAttribute("disabled"));
        Tick(layout, value: false);
        Assert.True(Button(layout, "Continue").HasAttribute("disabled"));

        Button(layout, "Continue").Click();

        Assert.Equal(["GET me"], Calls());
    }



    [Fact]
    public void Continue_when_the_box_is_ticked_accepts_the_version_shown_and_opens_the_page()
    {
        var module = JSInterop.SetupModule(TermsScript.Module);
        module.SetupVoid(TermsScript.OpenFunction, _ => true).SetVoidResult();
        module.SetupVoid(TermsScript.FocusPageFunction).SetVoidResult();
        var layout = Shell();
        module.VerifyInvoke(TermsScript.OpenFunction);
        module.VerifyNotInvoke(TermsScript.FocusPageFunction);

        Accept(layout);

        // Ticking the box drew the dialog again: it is made modal only once.
        module.VerifyInvoke(TermsScript.OpenFunction, calledTimes: 1);
        Assert.Equal(Page, layout.Find("h1").TextContent);
        Assert.Empty(layout.FindAll("dialog"));
        Assert.Equal(["GET me", "POST terms"], Calls());
        Assert.Equal($$"""{"version":{{Terms.CurrentVersion}}}""", _handler.Requests[1].Body);

        layout.Render(parameters => parameters.Add(shell => shell.Body, "<h1>Another page</h1>"));

        module.VerifyInvoke(TermsScript.FocusPageFunction, calledTimes: 1);
        Assert.Equal(2, _handler.Requests.Count);
    }



    [Fact]
    public void Decline_when_shown_is_the_sites_own_sign_out_with_an_antiforgery_token()
    {
        var dialog = Shell().FindComponent<TermsDialog>();
        var form = dialog.Find("form");

        Assert.Equal(("post", "authentication/sign-out"), (form.GetAttribute("method"), form.GetAttribute("action")));
        Assert.Equal("Decline and sign out", form.QuerySelector("fluent-button[type=submit]")?.TextContent.Trim());
        Assert.Single(dialog.FindComponents<AntiforgeryToken>());
    }



    [Fact]
    public void Render_when_the_script_does_not_load_still_shows_the_terms_and_opens_the_page()
    {
        JSInterop
            .SetupModule(TermsScript.Module)
            .SetupVoid(TermsScript.OpenFunction, _ => true)
            .SetException(new JSException("No module."));
        var layout = Shell();

        Assert.True(layout.Find("dialog").HasAttribute("open"));

        Accept(layout);

        Assert.Equal(Page, layout.Find("h1").TextContent);
    }



    [Fact]
    public void Render_when_the_sign_in_is_not_recorded_yet_records_it_and_shows_the_terms()
    {
        _answer = call => string.Equals(call, "GET me", StringComparison.Ordinal)
            ? Problem(HttpStatusCode.NotFound, UserErrors.NotFound.Name)
            : Person(accepted: false);

        var layout = Shell();

        Assert.NotEmpty(layout.FindAll("dialog"));
        Assert.Equal(["GET me", "POST sign-in"], Calls());
    }



    [Theory]
    [InlineData(HttpStatusCode.NotFound, "other.not_found")]
    [InlineData(HttpStatusCode.Forbidden, "user.not_found")]
    public void Render_when_the_account_cannot_be_read_says_why_shows_no_page_and_retry_asks_again(HttpStatusCode status, string code)
    {
        _answer = _ => Problem(status, code);

        var layout = Shell();

        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
        Assert.Empty(layout.FindAll("dialog"));
        Assert.Equal("The API's own words.", layout.Find(".terms-failure").TextContent);
        Assert.Contains("trace-1", layout.Find(".terms-trace").TextContent, StringComparison.Ordinal);
        Assert.Equal(["GET me"], Calls());

        _answer = _ => Person(accepted: true);
        Button(layout, "Retry").Click();

        Assert.Equal(Page, layout.Find("h1").TextContent);
        Assert.Empty(layout.FindAll(".terms-failure"));
    }



    [Fact]
    public void Render_when_something_else_answers_for_the_api_says_so_without_a_trace_id()
    {
        _answer = _ => RecordingHttpHandler.Json(HttpStatusCode.OK, "<html>");

        var layout = Shell();

        Assert.Equal(CallFailure.NoAnswer, layout.Find(".terms-failure").TextContent);
        Assert.Empty(layout.FindAll(".terms-trace"));
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Render_when_the_database_is_waking_says_so_and_goes_on_by_itself()
    {
        _answer = _ => Problem(HttpStatusCode.ServiceUnavailable, "database.waking");

        var layout = Shell();
        Assert.Equal("Loading…", layout.Find("[role=status]").TextContent);

        await UntilAsync(layout, ".readiness-warming-up");
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);

        _answer = _ => Person(accepted: false);
        await UntilAsync(layout, "dialog");
    }



    [Fact]
    public void Render_when_the_allowance_is_used_up_shows_that_and_no_page()
    {
        _answer = _ => Problem(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted");

        var layout = Shell();

        Assert.NotEmpty(layout.FindAll(".readiness-allowance-used-up"));
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Render_when_the_sign_in_is_over_offers_to_sign_in_again()
    {
        Services.AddSingleton(new WebSessions(new SessionLifetimeOptions(), _clock, new RecordingLogger()));
        _answer = _ => Problem(HttpStatusCode.ServiceUnavailable, "database.waking");
        var layout = Shell();

        _answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        await UntilAsync(layout, ".shell-error");

        Assert.Single(layout.FindComponents<SignInAgain>());
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public void Continue_when_the_sign_in_is_over_offers_to_sign_in_again()
    {
        Services.AddSingleton(new WebSessions(new SessionLifetimeOptions(), _clock, new RecordingLogger()));
        var layout = Shell();
        _answer = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        Accept(layout);

        Assert.Single(layout.FindComponents<SignInAgain>());
        Assert.Empty(layout.FindAll("dialog"));
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);
    }



    [Fact]
    public void Continue_when_accepting_fails_keeps_the_terms_says_why_and_tries_again()
    {
        var layout = Shell();
        _answer = _ => Problem(HttpStatusCode.UnprocessableEntity, "user.terms_version_not_current");

        Accept(layout);

        Assert.Equal("Your answer could not be saved. The API's own words.", layout.Find("dialog [role=alert]").TextContent);
        Assert.Equal("Trace id: trace-1", layout.Find("dialog .terms-trace").TextContent);
        Assert.Empty(layout.FindAll("dialog [role=status]"));
        Assert.DoesNotContain(Page, layout.Markup, StringComparison.Ordinal);

        _answer = _ => Person(accepted: true);
        Button(layout, "Continue").Click();

        Assert.Equal(Page, layout.Find("h1").TextContent);
    }



    [Fact]
    public void Render_when_nobody_signs_in_to_the_site_shows_the_page_and_asks_nothing()
    {
        using var open = new BunitContext();

        var gate = open.Render<TermsGate>(parameters => parameters.AddChildContent(Page));

        gate.MarkupMatches(Page);
    }



    private IRenderedComponent<MainLayout> Shell()
    {
        return Render<MainLayout>(parameters => parameters.Add(shell => shell.Body, $"<h1>{Page}</h1>"));
    }



    private static void Accept(IRenderedComponent<MainLayout> layout)
    {
        Tick(layout, value: true);
        Button(layout, "Continue").Click();
    }



    private static void Tick(IRenderedComponent<MainLayout> layout, bool value)
    {
        layout
            .Find("fluent-checkbox")
            .Change(value);
    }



    private async Task UntilAsync(IRenderedComponent<MainLayout> layout, string selector)
    {
        var turn = 0;
        while (layout.FindAll(selector).Count == 0)
        {
            turn++;
            Assert.True(turn <= 1_000, $"The layout never showed {selector}.");

            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(1), CancellationToken.None);
        }
    }



    /// <summary>The calls the API was sent, in order: the method and the last part of the path.</summary>
    private IEnumerable<string> Calls()
    {
        return _handler
            .Requests
            .Select(request => CallOf(request.Method, request.Uri));
    }



    private static string CallOf(HttpMethod method, Uri address)
    {
        return $"{method} {address.Segments[^1]}";
    }



    private static AngleSharp.Dom.IElement Button(IRenderedComponent<MainLayout> layout, string text)
    {
        return layout
            .FindAll("fluent-button")
            .Single(button => string.Equals(button.TextContent.Trim(), text, StringComparison.Ordinal));
    }



    private static HttpResponseMessage Person(bool accepted)
    {
        var person = new UserResponse
        (
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Ada Lovelace",
            "ada@example.com",
            UserRole.Editor,
            ActiveSearchCount: 0,
            ActiveSearchLimit: 5,
            TestClock.DefaultStart,
            DisclaimerVersionAccepted: accepted ? Terms.CurrentVersion : null,
            DisclaimerAcceptedUtc: accepted ? TestClock.DefaultStart : null,
            CanOwnSearch: accepted,
            TimeZoneId: null,
            DefaultAdultCount: 2,
            DefaultChildCount: 0,
            DefaultInfantCount: 0,
            SessionsValidAfterUtc: null,
            Version: 1
        );

        return RecordingHttpHandler.Json(HttpStatusCode.OK, JsonSerializer.Serialize(person, ContractsJson.Default.UserResponse));
    }



    private static HttpResponseMessage Problem(HttpStatusCode status, string code)
    {
        var problem = new ProblemResponse("https://example.com/errors", (int)status, "The API's own words.", code, "error", "trace-1");
        var answer = RecordingHttpHandler.Json(status, JsonSerializer.Serialize(problem, ContractsJson.Default.ProblemResponse));
        answer.Headers.RetryAfter = new RetryConditionHeaderValue(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));

        return answer;
    }
}
