using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Wolfgang.Barefoot.Core.SystemStatus;

namespace Wolfgang.Barefoot.Web.Components.Readiness;

/// <summary>
/// The page shown while the monthly free database allowance is used up (ADR 0001 §3): when the site
/// comes back, in UTC and in the viewer's own time, in the sentence the command-line tools print
/// (<see cref="FreeAllowance.UsedUp"/>), and a Retry button.
/// </summary>
/// <remarks>
/// The viewer's time zone is the browser's: the server cannot know it, so once the page is shown it
/// asks the browser (<see cref="Module"/>) for its IANA time-zone name. A name this server does not
/// know, or a browser that does not answer, gives UTC. The sentence is shown once the zone is known.
/// </remarks>
public sealed partial class AllowanceUsedUp
{
    /// <summary>The script module that names the browser's time zone.</summary>
    internal const string Module = "./time-zone.js";

    /// <summary>The function of <see cref="Module"/> that answers the name.</summary>
    internal const string TimeZoneFunction = "timeZone";

    private TimeZoneInfo? _zone;



    /// <summary>The instant the allowance comes back, in any offset.</summary>
    [Parameter]
    [EditorRequired]
    public DateTimeOffset ResetsAtUtc { get; set; }



    /// <summary>What Retry does: run the page's calls again.</summary>
    [Parameter]
    public EventCallback OnRetry { get; set; }



    [Inject]
    private IJSRuntime Browser { get; set; } = null!;



    private string? Sentence => _zone is null ? null : FreeAllowance.UsedUp(ResetsAtUtc, _zone);



    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _zone = await BrowserTimeZoneAsync().ConfigureAwait(true);
        StateHasChanged();
    }



    private async Task<TimeZoneInfo> BrowserTimeZoneAsync()
    {
        try
        {
            var module = await Browser
                .InvokeAsync<IJSObjectReference>("import", Module)
                .ConfigureAwait(true);

            await using (module.ConfigureAwait(true))
            {
                var name = await module
                    .InvokeAsync<string?>(TimeZoneFunction)
                    .ConfigureAwait(true);

                return name is not null && TimeZoneInfo.TryFindSystemTimeZoneById(name, out var zone)
                    ? zone
                    : TimeZoneInfo.Utc;
            }
        }
        catch (JSException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
