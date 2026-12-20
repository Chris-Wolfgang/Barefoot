using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;
using Wolfgang.Barefoot.Api.Access;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// An API signed in by <see cref="SignInMode.Entra"/> that trusts a signing key made for the test run
/// instead of Entra's, and the tokens that key signs: no test reaches Entra.
/// </summary>
internal static class EntraTokens
{
    /// <summary>The tenant of the test app registration.</summary>
    public static readonly Guid TenantId = Guid.Parse("50000000-0000-4000-8000-000000000001");

    /// <summary>The audience a token must be issued for.</summary>
    public const string Audience = "api://barefoot-test";

    /// <summary>The key the API trusts, made afresh for each test run.</summary>
    public static readonly SymmetricSecurityKey TrustedKey = new(RandomNumberGenerator.GetBytes(32));

    /// <summary>The issuer the API trusts.</summary>
    public static readonly string Issuer = $"https://login.microsoftonline.com/{TenantId}/v2.0";

    /// <summary>The settings of the test app registration.</summary>
    public static readonly IReadOnlyList<KeyValuePair<string, string?>> Settings =
    [
        new("AzureAd:Instance", "https://login.microsoftonline.com/"),
        new("AzureAd:TenantId", TenantId.ToString()),
        new("AzureAd:ClientId", "60000000-0000-4000-8000-000000000001"),
        new("AzureAd:Audience", Audience),
    ];



    /// <summary>
    /// The instant now by the real clock, which the token handler checks a token's lifetime against.
    /// </summary>
    public static DateTime UtcNow()
    {
#pragma warning disable RS0030 // The token handler checks a token's lifetime against the real clock, not a TimeProvider, so the tokens are dated by it.
        return TimeProvider.System.GetUtcNow().UtcDateTime;
#pragma warning restore RS0030
    }



    /// <summary>
    /// Builds an API signed in by Entra, as <see cref="SignIn.AddSignIn"/> adds it, that trusts
    /// <see cref="TrustedKey"/> and <see cref="Issuer"/> in place of Entra's published ones.
    /// </summary>
    public static WebApplication Build()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>(SignIn.ModeKey, "Entra"), .. Settings]);
        builder.AddSignIn();
        builder
            .Services
            .PostConfigure<JwtBearerOptions>(SignInHandler.SchemeName, TrustTestKey);

        return builder.Build();
    }



    /// <summary>
    /// A token signed by <paramref name="key"/> (the trusted one when not given), for
    /// <paramref name="audience"/> (the API's when not given), issued at <paramref name="issuedAt"/> and
    /// valid for an hour, carrying <paramref name="claims"/>.
    /// </summary>
    public static string Create
    (
        IEnumerable<Claim> claims,
        DateTime issuedAt,
        SecurityKey? key = null,
        string audience = Audience
    )
    {
        return new JsonWebTokenHandler()
            .CreateToken
            (
                new SecurityTokenDescriptor
                {
                    Issuer = Issuer,
                    Audience = audience,
                    IssuedAt = issuedAt,
                    NotBefore = issuedAt,
                    Expires = issuedAt.AddHours(1),
                    Subject = new ClaimsIdentity(claims),
                    SigningCredentials = new SigningCredentials(key ?? TrustedKey, SecurityAlgorithms.HmacSha256),
                }
            );
    }



    private static void TrustTestKey(JwtBearerOptions options)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(TrustedKey);
        options.Configuration = configuration;
        options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        options.TokenValidationParameters.ValidIssuer = Issuer;
        options.TokenValidationParameters.IssuerValidator = null;
        options.TokenValidationParameters.IssuerSigningKey = TrustedKey;
    }
}
