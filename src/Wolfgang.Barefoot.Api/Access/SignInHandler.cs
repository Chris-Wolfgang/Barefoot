using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Entities;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// Signs a request in by the API's <see cref="SignInMode"/>. A request it does not sign in is
/// challenged with a bare <c>401</c> and refused with a bare <c>403</c>, which the status-code pages
/// turn into problem details: the API never redirects (ADR 0005).
/// </summary>
internal sealed class SignInHandler : AuthenticationHandler<SignInOptions>
{
    /// <summary>The name of the one scheme the API has.</summary>
    public const string SchemeName = "Barefoot";



    public SignInHandler(IOptionsMonitor<SignInOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }



    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Options.Mode != SignInMode.Local)
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var caller = new UnassignedCaller();
        Claim[] claims =
        [
            new(CallerClaims.ObjectId, caller.PersonId!.Value.ToString()),
            new(CallerClaims.Name, AppUser.UnassignedDisplayName),
            .. caller.Roles.Select(role => new Claim(CallerClaims.Role, role)),
        ];
        var identity = new ClaimsIdentity(claims, SchemeName, CallerClaims.ObjectId, CallerClaims.Role);

        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
