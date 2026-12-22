using Microsoft.FluentUI.AspNetCore.Components;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.ApiAccess;
using Wolfgang.Barefoot.Web.Components;
using Wolfgang.Barefoot.Web.Hardening;

namespace Wolfgang.Barefoot.Web;

/// <summary>
/// Builds the web host: a Blazor Web App whose every page runs <c>InteractiveServer</c> (ADR 0008 §1),
/// on Fluent UI Blazor (ADR 0008 §2).
/// </summary>
internal static class WebHost
{
    /// <summary>The path the container's probe asks whether the host is up. It does not call the API.</summary>
    internal const string HealthPath = "/health";



    /// <summary>
    /// Builds the web host from a command line. The host is not started.
    /// </summary>
    /// <param name="args">The command line, without the name of the executable.</param>
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder
            .Services
            .AddRazorComponents()
            .AddInteractiveServerComponents();

        builder
            .Services
            .AddFluentUIComponents();

#pragma warning disable RS0030 // Only the composition root names the system clock; the API client waits on what it is handed.
        builder
            .Services
            .AddSingleton(TimeProvider.System);
#pragma warning restore RS0030

        builder.AddWebSignIn();

        // The API's address is checked when the host starts, by key (docs/SETTINGS.md).
        builder
            .Services
            .AddBarefootApi();

        // Liveness only: answering it never calls the API, so a probe never wakes the database (ADR 0001).
        builder
            .Services
            .AddHealthChecks();

        // Session lifetimes are checked when the host starts, by key (docs/SETTINGS.md); ADR 0005 Hardening.
        builder.AddWebHardening();

        var app = builder.Build();

        // First: forwarded headers behind a proxy, then the security headers on every answer, before sign-in.
        app.UseWebHardening();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseWebSignIn();

        // The component endpoints carry anti-forgery metadata, so a form post without a valid token is refused.
        app.UseAntiforgery();

        app.MapSiteAssets();

        app
            .MapRazorComponents<App>()
            .AddInteractiveServerRenderMode();

        app
            .MapHealthChecks(HealthPath)
            .AllowAnonymous();

        return app;
    }
}
