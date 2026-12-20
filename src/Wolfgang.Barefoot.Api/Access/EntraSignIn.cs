using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Identity.Web;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// The sign-in of <see cref="SignInMode.Entra"/> (ADR 0005): the API validates the Entra token a
/// request carries with <c>Microsoft.Identity.Web</c>, under the one scheme the API has, and keeps the
/// claims under the names the token gives them (<see cref="CallerClaims"/>).
/// </summary>
/// <remarks>
/// A person's token and a service principal's (client credentials) are validated alike: both carry
/// <c>oid</c> and <c>roles</c>. A request without a token is not signed in, so an endpoint that needs a
/// caller answers <c>401</c>; the handler writes no body, so the status-code pages answer it as a problem
/// detail and the API never redirects.
/// </remarks>
internal static class EntraSignIn
{
    /// <summary>The configuration section of the API's app registration.</summary>
    public const string SectionName = "AzureAd";



    /// <summary>
    /// The keys of <see cref="SectionName"/> the sign-in needs: the sign-in authority, the tenant, the
    /// API's app registration and the audience a token must be issued for.
    /// </summary>
    internal static readonly IReadOnlyList<string> RequiredKeys = ["Instance", "TenantId", "ClientId", "Audience"];



    /// <summary>
    /// Adds the scheme that validates Entra tokens.
    /// </summary>
    /// <exception cref="InvalidOperationException">A key of <see cref="RequiredKeys"/> is not set. The API does not start.</exception>
    public static void AddEntraSignIn(this AuthenticationBuilder authentication, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(authentication);
        ArgumentNullException.ThrowIfNull(configuration);

        var section = configuration.GetSection(SectionName);
        RequireKeys(section);

        authentication.AddMicrosoftIdentityWebApi(section, SignInHandler.SchemeName);

        authentication
            .Services
            .PostConfigure<JwtBearerOptions>(SignInHandler.SchemeName, KeepClaimNames);
    }



    /// <summary>
    /// Refuses a section that lacks a key of <see cref="RequiredKeys"/>, naming every one it lacks.
    /// </summary>
    /// <exception cref="InvalidOperationException">A key is not set.</exception>
    internal static void RequireKeys(IConfigurationSection section)
    {
        ArgumentNullException.ThrowIfNull(section);

        var missing = RequiredKeys
            .Where(key => string.IsNullOrWhiteSpace(section[key]))
            .Select(key => $"{SectionName}:{key}")
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException($"{SignIn.ModeKey} is Entra, which needs {string.Join(", ", missing)}. Set them from the API's app registration.");
        }
    }



    /// <summary>
    /// Keeps each claim under the name the token gives it, so <c>oid</c>, <c>roles</c>, <c>name</c> and
    /// <c>iat</c> are read as the local sign-in writes them, and makes <c>name</c> and <c>roles</c> the
    /// identity's name and roles.
    /// </summary>
    internal static void KeepClaimNames(JwtBearerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.MapInboundClaims = false;
        options.TokenValidationParameters.NameClaimType = CallerClaims.Name;
        options.TokenValidationParameters.RoleClaimType = CallerClaims.Role;
    }
}
