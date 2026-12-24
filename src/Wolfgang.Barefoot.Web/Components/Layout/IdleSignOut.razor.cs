using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Components.Layout;

/// <summary>
/// Signs an open page out when its person has not used the site for the idle lifetime (Barefoot#58), and warns
/// them shortly before, with a button to stay (WCAG 2.2.1). The rule itself is <see cref="SessionActivity"/>.
/// </summary>
/// <remarks>
/// The time runs here, on the server, whatever the browser does: a page whose script is stopped or whose
/// computer sleeps is signed out like any other. The browser only reports activity (<see cref="IdleScript"/>).
/// No step calls the API. Where nobody signs in to the web host it only shows the site.
/// </remarks>
public sealed partial class IdleSignOut : IDisposable
{
    /// <summary>How often the time left is shown again during the warning, and activity in another page noticed.</summary>
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

    private readonly CancellationTokenSource _gone = new();

    private IdleWarning _warning = null!;

    private WebSessions? _sessions;

    private ClaimsPrincipal _person = null!;

    private bool _ended;



    /// <summary>The site: everything a person sees.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }



    /// <summary>Who is signed in; not given where no sign-in is set up, as in a component test.</summary>
    [CascadingParameter]
    private Task<AuthenticationState>? Authentication { get; set; }



    [Inject]
    private IServiceProvider Services { get; set; } = null!;



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    [Inject]
    private NavigationManager Navigation { get; set; } = null!;



    /// <summary>Stops the watch when the page goes.</summary>
    public void Dispose()
    {
        _gone.Cancel();

        // Stryker disable once Statement : a source with no timer holds nothing to free, so disposing it changes nothing a test can see.
        _gone.Dispose();
    }



    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Only once the circuit is up: a prerendered page is not open anywhere yet.
        if (firstRender && Authentication is not null && Services.GetService<WebSessions>() is { } sessions)
        {
            var token = _gone.Token;
            _person = (await Authentication.WaitAsync(token).ConfigureAwait(true)).User;

            // Nobody signed in has no session to end.
            if (_person.FindFirst(WebSession.IdClaim) is not null)
            {
                _sessions = sessions;

                // Side by side: a browser that does not answer holds nothing up.
                await Task
                    .WhenAll(IdleScript.StartAsync(Browser, sessions.Activity), WatchAsync(sessions, token))
                    .ConfigureAwait(true);
            }
        }
    }



    private async Task WatchAsync(WebSessions sessions, CancellationToken cancellationToken)
    {
        try
        {
            while (!sessions.IsOver(_person))
            {
                var left = sessions.Activity.LeftOf(_person);
                var unwarned = left - sessions.Activity.Warning;
                await _warning.ShowAsync(unwarned > TimeSpan.Zero ? null : left).ConfigureAwait(true);

                await Task
                    .Delay(unwarned > TimeSpan.Zero ? unwarned : Tick, sessions.Activity.Clock, cancellationToken)
                    .ConfigureAwait(true);
            }

            End(sessions);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The page is gone.
        }
    }



    private async Task StayAsync()
    {
        // When it is refused the session is over, and the watch says so at its next tick.
        if (_sessions!.Touch(_person))
        {
            await _warning.ShowAsync(left: null).ConfigureAwait(true);

            // The cookie can only be renewed by a request of the browser.
            await IdleScript.ReportAsync(Browser).ConfigureAwait(true);
        }
    }



    private void End(WebSessions sessions)
    {
        // One ended already, by another page or because its token was lost, keeps its reason.
        if (!sessions.HasEnded(_person))
        {
            sessions.End(_person, lostToken: false);
        }

        _ended = true;
        StateHasChanged();
        Leave();
    }



    private void Leave()
    {
        Navigation.Refresh(forceReload: true);
    }
}
