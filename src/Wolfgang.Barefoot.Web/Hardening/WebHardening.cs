using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Web.Hardening;

/// <summary>
/// The web host's hardening (ADR 0005, Hardening): the session lifetimes as bootstrap configuration,
/// forwarded headers honoured only behind a proxy, and the security headers on every answer.
/// </summary>
/// <remarks>
/// The web host adds no response compression, so no answer of an authentication endpoint is ever
/// compressed (BREACH). Static assets are served precompressed from the build; they carry no secret.
/// </remarks>
internal static class WebHardening
{
    /// <summary>
    /// The configuration key that says the host runs behind a proxy (Container Apps ingress), whose
    /// <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> are then honoured. Off by default.
    /// </summary>
    internal const string BehindProxyKey = "Hosting:BehindProxy";



    /// <summary>
    /// Binds <see cref="SessionLifetimeOptions"/>, checked by
    /// <see cref="SessionLifetimeOptionsValidator"/> when the host starts, and says which forwarded
    /// headers are honoured behind a proxy.
    /// </summary>
    /// <param name="builder">The builder of the host.</param>
    public static WebApplicationBuilder AddWebHardening(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptions<SessionLifetimeOptions>()
            .BindConfiguration(SessionLifetimeOptions.SectionName)
            .ValidateOnStart();

        builder
            .Services
            .AddSingleton<IValidateOptions<SessionLifetimeOptions>, SessionLifetimeOptionsValidator>()
            .Configure<ForwardedHeadersOptions>
            (
                options =>
                {
                    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

                    // The ingress's address is not known in advance; the host is reachable only through it.
                    options.KnownIPNetworks.Clear();
                    options.KnownProxies.Clear();
                }
            );

        return builder;
    }



    /// <summary>
    /// Honours forwarded headers when <see cref="BehindProxyKey"/> is set, then sends the security
    /// headers. Called first, so that every later middleware sees the caller's scheme and every answer
    /// carries the headers.
    /// </summary>
    /// <param name="app">The application.</param>
    public static WebApplication UseWebHardening(this WebApplication app)
    {
        if (app.Configuration.GetValue<bool>(BehindProxyKey))
        {
            app.UseForwardedHeaders();
        }

        app.UseSecurityHeaders();

        return app;
    }
}
