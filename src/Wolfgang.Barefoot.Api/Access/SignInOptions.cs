using Microsoft.AspNetCore.Authentication;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// The options of <see cref="SignInHandler"/>: the mode it signs requests in by.
/// </summary>
internal sealed class SignInOptions : AuthenticationSchemeOptions
{
    /// <summary>The mode, from <see cref="SignIn.ModeKey"/>.</summary>
    public SignInMode Mode { get; set; }
}
