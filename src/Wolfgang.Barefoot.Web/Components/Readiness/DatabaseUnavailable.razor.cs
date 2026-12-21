using Microsoft.AspNetCore.Components;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.Web.Components.Readiness;

/// <summary>
/// The page shown when the API could not reach the database within its retry budget (ADR 0001 §2):
/// what the API said, the trace id that finds it in the log, and a Retry button. The API probes the
/// database again only when a request arrives, so nothing here asks by itself.
/// </summary>
public sealed partial class DatabaseUnavailable
{
    /// <summary>The API's answer.</summary>
    [Parameter]
    [EditorRequired]
    public ProblemResponse Problem { get; set; } = null!;



    /// <summary>What Retry does: run the page's calls again.</summary>
    [Parameter]
    public EventCallback OnRetry { get; set; }
}
