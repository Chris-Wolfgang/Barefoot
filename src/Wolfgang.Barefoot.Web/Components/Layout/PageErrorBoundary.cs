using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Components.Layout;

/// <summary>
/// The error boundary around every page (ADR 0008 §13). It logs what a page failed with, except that a
/// session has ended: that is no error, and its text can hold what Entra said about the person.
/// </summary>
/// <remarks>
/// The layout, and this boundary in it, stay from one page to the next. So that a page which failed
/// does not stand in for every page after it, the next page the navigation goes to is shown again.
/// </remarks>
public sealed class PageErrorBoundary : ErrorBoundary
{
    /// <summary>The address of the page that failed, or <see langword="null"/> before one has.</summary>
    private string? _failedAt;



    [Inject]
    private NavigationManager Navigation { get; set; } = null!;



    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        // The layout draws the page again once the address has changed: the failure belongs to the page left.
        if (!string.Equals(Navigation.Uri, _failedAt, StringComparison.Ordinal))
        {
            Recover();
        }
    }



    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        _failedAt = Navigation.Uri;

        return SignInNeeded.IsOfTheSession(exception)
            ? Task.CompletedTask
            : base.OnErrorAsync(exception);
    }
}
