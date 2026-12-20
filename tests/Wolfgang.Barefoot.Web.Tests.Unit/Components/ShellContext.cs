using Bunit;
using Microsoft.FluentUI.AspNetCore.Components;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components;

/// <summary>
/// A bUnit context with the Fluent UI services the shell's components need. Calls into the browser
/// are answered with nothing, as no browser is there; a test reads them from <c>JSInterop.Invocations</c>.
/// </summary>
public abstract class ShellContext : BunitContext
{
    /// <summary>Adds the Fluent UI services and answers every call into the browser.</summary>
    protected ShellContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddFluentUIComponents();
    }
}
