using System.Globalization;
using System.Net;
using System.Security.Claims;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Identity.Client;
using Microsoft.Identity.Web;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.Layout;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// <see cref="MainLayout"/> around a page whose session has ended (Barefoot#58): the session is ended on the
/// server and the page's own address is loaded again, once, whichever page it was.
/// </summary>
public sealed class SignInAgainTests : ShellContext
{
    private const string Ordinary = "Something went wrong on this page. The rest of the site still works; reload the page to try again.";

    private const string Id = "the-session";

    private readonly FakeTimeProvider _clock = TestClock.Create();

    private readonly WebSessions _sessions;

    private readonly RecordingErrorBoundaryLogger _errors = new();



    public SignInAgainTests()
    {
        _sessions = new WebSessions(new SessionLifetimeOptions(), _clock, new RecordingLogger());
        Services.AddSingleton(_sessions);
        Services.Replace(ServiceDescriptor.Singleton<IErrorBoundaryLogger>(_errors));
    }



    /// <summary>Every failure that means the session has ended, and whether it is logged as an error.</summary>
    public static readonly TheoryData<Exception, bool> Endings = new()
    {
        { new SessionOverException(), false },
        { new MicrosoftIdentityWebChallengeUserException(new MsalUiRequiredException("user_null", "ada@example.com"), ["scope"]), false },
        { new ApiCallException(HttpStatusCode.Unauthorized, null), true },
    };



    [Theory]
    [MemberData(nameof(Endings), DisableDiscoveryEnumeration = true)]
    public void Render_when_the_session_has_ended_ends_it_and_loads_the_same_address_again(Exception failure, bool logged)
    {
        var person = SignedIn(WebSessions.ReplaceAfter);
        var navigation = Services.GetRequiredService<BunitNavigationManager>();
        navigation.NavigateTo("searches?tab=mine");
        var address = navigation.Uri;

        var layout = Fail(failure);

        Assert.Equal("Your session has ended. Taking you to sign in again…", layout.Find("[role=status]").TextContent);
        Assert.DoesNotContain("ada@example.com", layout.Markup, StringComparison.Ordinal);
        layout.WaitForAssertion(() => Assert.True(_sessions.HasEnded(person)));
        var load = Assert.Single(navigation.History);
        Assert.Equal((address, true), (load.Uri, load.Options.ForceLoad));
        Assert.Equal(failure is MicrosoftIdentityWebChallengeUserException, _sessions.HasLostToken(person));
        Assert.Equal(logged ? [failure] : [], _errors.Logged);
    }



    [Theory]
    [MemberData(nameof(Endings), DisableDiscoveryEnumeration = true)]
    public void Render_when_the_session_has_ended_before_the_page_awaits_anything_loads_the_address_again(Exception failure, bool logged)
    {
        var person = SignedIn(WebSessions.ReplaceAfter);

        var layout = Fail(failure, atOnce: true);

        Assert.Equal("Your session has ended. Taking you to sign in again…", layout.Find("[role=status]").TextContent);
        layout.WaitForAssertion(() => Assert.True(_sessions.HasEnded(person)));
        Assert.Equal(failure is MicrosoftIdentityWebChallengeUserException, _sessions.HasLostToken(person));
        Assert.Equal(logged ? 1 : 0, _errors.Logged.Count);
    }



    [Fact]
    public void Render_when_a_session_that_has_just_begun_is_refused_asks_the_person_instead_of_going_round()
    {
        var person = SignedIn(WebSessions.ReplaceAfter - TimeSpan.FromSeconds(1));

        var layout = Fail(new ApiCallException(HttpStatusCode.Unauthorized, null));

        Assert.StartsWith("You have been signed out.", layout.Find("[role=alert]").TextContent, StringComparison.Ordinal);
        Assert.False(_sessions.HasEnded(person));
        Assert.Empty(Services.GetRequiredService<BunitNavigationManager>().History);

        layout.Find("fluent-button").Click();

        Assert.True(_sessions.HasEnded(person));
        Assert.True(Assert.Single(Services.GetRequiredService<BunitNavigationManager>().History).Options.ForceLoad);
    }



    [Fact]
    public void Render_when_the_failure_is_the_pages_own_says_so_and_keeps_the_session()
    {
        var person = SignedIn(WebSessions.ReplaceAfter);
        var failure = new ApiCallException(HttpStatusCode.InternalServerError, null);

        var layout = Fail(failure);

        Assert.Equal(Ordinary, layout.Find("[role=alert]").TextContent);
        Assert.False(_sessions.HasEnded(person));
        Assert.Equal([failure], _errors.Logged);
    }



    [Fact]
    public void Render_when_nobody_is_signed_in_shows_the_ordinary_failure()
    {
        AddAuthorization();

        var layout = Fail(new ApiCallException(HttpStatusCode.Unauthorized, null));

        Assert.Equal(Ordinary, layout.Find("[role=alert]").TextContent);
    }



    private ClaimsPrincipal SignedIn(TimeSpan ago)
    {
        Claim[] claims =
        [
            new Claim(WebSession.IdClaim, Id),
            new Claim(WebSession.SignedInAtClaim, (_clock.GetUtcNow() - ago).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)),
        ];
        AddAuthorization()
            .SetAuthorized("Ada Lovelace")
            .SetClaims(claims);

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }



    private IRenderedComponent<MainLayout> Fail(Exception failure, bool atOnce = false)
    {
        var layout = Render<MainLayout>
        (
            parameters => parameters.Add
            (
                shell => shell.Body,
                builder =>
                {
                    builder.OpenComponent<PageFailingWith>(0);
                    builder.AddAttribute(1, nameof(PageFailingWith.Failure), failure);
                    builder.AddAttribute(2, nameof(PageFailingWith.AtOnce), atOnce);
                    builder.CloseComponent();
                }
            )
        );

        // Unless it fails at once, the page fails after an await, as one that waits for the API does.
        layout.WaitForElement("[role=status], [role=alert]");

        return layout;
    }



    /// <summary>A page that fails with a given exception while it loads.</summary>
    private sealed class PageFailingWith : ComponentBase
    {
        /// <summary>What it fails with.</summary>
        [Parameter]
        public Exception Failure { get; set; } = null!;



        /// <summary>Whether it fails before it awaits anything.</summary>
        [Parameter]
        public bool AtOnce { get; set; }



        /// <inheritdoc />
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                if (!AtOnce)
                {
                    await Task.Yield();
                }

                throw Failure;
            }
        }
    }
}
