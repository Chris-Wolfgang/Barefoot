using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Validators;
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
    public static readonly string Issuer = IssuerOf(TenantId);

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
    /// The issuer of the Entra tokens of the tenant <paramref name="tenantId"/>.
    /// </summary>
    public static string IssuerOf(Guid tenantId)
    {
        return $"https://login.microsoftonline.com/{tenantId}/v2.0";
    }



    /// <summary>
    /// Builds an API signed in by Entra, as <see cref="SignIn.AddSignIn"/> adds it, that trusts
    /// <see cref="TrustedKey"/> and <see cref="Issuer"/> in place of Entra's published ones. The tenant is
    /// checked by the issuer validator <c>Microsoft.Identity.Web</c> installs, an
    /// <see cref="AadIssuerValidator"/>, reading the test configuration in place of Entra's metadata.
    /// </summary>
    public static WebApplication Build()
    {
        var builder = CreateBuilder();
        builder
            .Services
            .PostConfigure<JwtBearerOptions>(SignInHandler.SchemeName, TrustTestKey);

        return builder.Build();
    }



    /// <summary>
    /// Builds an API signed in by Entra exactly as <see cref="SignIn.AddSignIn"/> adds it, trusting
    /// Entra's published keys and metadata. It validates no token without reaching Entra.
    /// </summary>
    public static WebApplication BuildAsAdded()
    {
        return CreateBuilder().Build();
    }



    /// <summary>
    /// A token signed by <paramref name="key"/> (the trusted one when not given), for
    /// <paramref name="audience"/> (the API's when not given), issued at <paramref name="issuedAt"/> and
    /// valid for an hour by the tenant <paramref name="tenantId"/> (the API's when not given), carrying
    /// <paramref name="claims"/> and the tenant's <c>tid</c>.
    /// </summary>
    public static string Create
    (
        IEnumerable<Claim> claims,
        DateTime issuedAt,
        SecurityKey? key = null,
        string audience = Audience,
        Guid? tenantId = null
    )
    {
        var tenant = tenantId ?? TenantId;

        return new JsonWebTokenHandler()
            .CreateToken
            (
                new SecurityTokenDescriptor
                {
                    Issuer = IssuerOf(tenant),
                    Audience = audience,
                    IssuedAt = issuedAt,
                    NotBefore = issuedAt,
                    Expires = issuedAt.AddHours(1),
                    Subject = new ClaimsIdentity(claims),
                    Claims = new Dictionary<string, object> { ["tid"] = tenant.ToString() },
                    SigningCredentials = new SigningCredentials(key ?? TrustedKey, SecurityAlgorithms.HmacSha256),
                }
            );
    }



    private static WebApplicationBuilder CreateBuilder()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });

        // Microsoft.Identity.Web hands the logger of the API that configured it last to the token
        // handlers of the whole process, so no API here logs anywhere a disposed one could break.
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>(SignIn.ModeKey, "Entra"), .. Settings]);
        builder.AddSignIn();

        return builder;
    }



    /// <summary>
    /// Trusts <see cref="TrustedKey"/> and <see cref="Issuer"/>, and has the issuer validator
    /// <c>Microsoft.Identity.Web</c> installs read them: Microsoft.Identity.Web keeps one validator per
    /// authority for the whole process, which fetches Entra's metadata, so the test host makes its own for
    /// the same authority, fed from the test configuration.
    /// </summary>
    private static void TrustTestKey(JwtBearerOptions options)
    {
        var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
        configuration.SigningKeys.Add(TrustedKey);
        var configurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
        options.Configuration = configuration;
        options.ConfigurationManager = configurationManager;
        options.TokenValidationParameters.IssuerSigningKey = TrustedKey;
        options.TokenValidationParameters.IssuerValidator = AadIssuerValidator
            .GetAadIssuerValidator
            (
                options.Authority,
                httpClient: null,
                _ => configurationManager
            )
            .Validate;
    }
}
