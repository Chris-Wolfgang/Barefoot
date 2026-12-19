using Microsoft.AspNetCore.Components;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// A page that throws while it is rendered, as a screen with an error it did not expect would.
/// </summary>
public sealed class FailingPage : ComponentBase
{
    /// <summary>The page as the body of a layout.</summary>
    public static readonly RenderFragment Fragment = builder =>
    {
        builder.OpenComponent<FailingPage>(0);
        builder.CloseComponent();
    };



    /// <inheritdoc />
    protected override void OnInitialized()
    {
        throw new InvalidOperationException("The page failed.");
    }
}
