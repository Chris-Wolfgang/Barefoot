using System.Security.Cryptography;

namespace Wolfgang.Barefoot.Web.Hardening;

/// <summary>
/// The headers every answer of the web host carries (ADR 0005, Hardening): a content security policy,
/// <c>X-Content-Type-Options: nosniff</c>, a referrer policy and a permissions policy.
/// </summary>
/// <remarks>
/// The policy allows only what a Blazor Server app on Fluent UI needs. Scripts come from the site, plus
/// the one inline script the page has, the import map, which carries the nonce of the request
/// (<see cref="NonceOf"/>); no script is ever inline otherwise. Styles may be inline, because Blazor
/// and Fluent UI write <c>style</c> attributes and the reconnect dialog adds a <c>style</c> element;
/// a style cannot run code. The circuit's WebSocket goes to the site itself, which <c>'self'</c>
/// covers. Fluent UI draws some of its glyphs from <c>data:</c> images.
/// </remarks>
internal static class SecurityHeaders
{
    /// <summary>The referrer policy: no address of this site is sent to another, or to itself.</summary>
    internal const string ReferrerPolicy = "no-referrer";

    /// <summary>The permissions policy: the site uses none of the browser's sensors or devices.</summary>
    internal const string PermissionsPolicy = "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";

    private static readonly object NonceKey = new();



    /// <summary>
    /// Gives the request a nonce and sends the headers with its answer, whatever later middleware or
    /// the framework set: they are written as the answer starts.
    /// </summary>
    /// <param name="app">The application.</param>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
    {
        return app.Use
        (
            (context, next) =>
            {
                var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
                context.Items[NonceKey] = nonce;

                context.Response.OnStarting
                (
                    () =>
                    {
                        var headers = context.Response.Headers;
                        headers.ContentSecurityPolicy = ContentSecurityPolicy(nonce);
                        headers.XContentTypeOptions = "nosniff";
                        headers["Referrer-Policy"] = ReferrerPolicy;
                        headers["Permissions-Policy"] = PermissionsPolicy;
                        return Task.CompletedTask;
                    }
                );

                return next(context);
            }
        );
    }



    /// <summary>The content security policy of an answer whose inline script carries <paramref name="nonce"/>.</summary>
    /// <param name="nonce">The nonce of the request.</param>
    internal static string ContentSecurityPolicy(string nonce)
    {
        return "default-src 'self'; "
            + $"script-src 'self' 'nonce-{nonce}'; "
            + "style-src 'self' 'unsafe-inline'; " // DevSkim: ignore DS172412 - a CSP keyword, not C# unsafe code
            + "img-src 'self' data:; "
            + "object-src 'none'; "
            + "base-uri 'self'; "
            + "frame-ancestors 'none'";
    }



    /// <summary>
    /// The nonce of the request, for the page's one inline script; <see langword="null"/> when the page
    /// is not rendered for a request, which then has no policy either.
    /// </summary>
    /// <param name="context">The request, if any.</param>
    public static string? NonceOf(HttpContext? context)
    {
        return context is not null && context.Items.TryGetValue(NonceKey, out var nonce)
            ? nonce as string
            : null;
    }
}
