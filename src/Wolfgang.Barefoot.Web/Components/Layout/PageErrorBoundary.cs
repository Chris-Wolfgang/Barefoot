using Microsoft.AspNetCore.Components.Web;
using Wolfgang.Barefoot.Web.Access;

namespace Wolfgang.Barefoot.Web.Components.Layout;

/// <summary>
/// The error boundary around every page (ADR 0008 §13). It logs what a page failed with, except that a
/// session has ended: that is no error, and its text can hold what Entra said about the person.
/// </summary>
public sealed class PageErrorBoundary : ErrorBoundary
{
    /// <inheritdoc />
    protected override Task OnErrorAsync(Exception exception)
    {
        return SignInNeeded.IsOfTheSession(exception)
            ? Task.CompletedTask
            : base.OnErrorAsync(exception);
    }
}
