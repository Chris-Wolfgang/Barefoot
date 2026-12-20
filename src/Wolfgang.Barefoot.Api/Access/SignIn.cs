using Microsoft.AspNetCore.Authorization;
using Wolfgang.Barefoot.Core.Access;

namespace Wolfgang.Barefoot.Api.Access;

/// <summary>
/// Adds the API's sign-in: the scheme of <see cref="SignInHandler"/>, a policy per permission, and the
/// <see cref="ICaller"/> of each request.
/// </summary>
internal static class SignIn
{
    /// <summary>The configuration key that names the <see cref="SignInMode"/>.</summary>
    public const string ModeKey = "Auth:Mode";



    /// <summary>
    /// Adds the sign-in by the mode the configuration names.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="ModeKey"/> names no mode, names <see cref="SignInMode.Local"/> outside a
    /// Development environment, or names <see cref="SignInMode.Entra"/> without a key Entra needs
    /// (<see cref="EntraSignIn"/>). The API does not start.
    /// </exception>
    public static void AddSignIn(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var mode = ModeOf(builder.Configuration, builder.Environment);

        var authentication = builder
            .Services
            .AddAuthentication(SignInHandler.SchemeName);

        if (mode == SignInMode.Entra)
        {
            authentication.AddEntraSignIn(builder.Configuration);
        }
        else
        {
            authentication.AddScheme<SignInOptions, SignInHandler>(SignInHandler.SchemeName, options => options.Mode = mode);
        }

        builder
            .Services
            .AddAuthorization(options => options.AddPermissionPolicies())
            .AddSingleton<IAuthorizationHandler, PermissionHandler>();

        builder
            .Services
            .AddHttpContextAccessor()
            .AddScoped<ICaller, RequestCaller>()
            .AddScoped<ICallerIdentity, RequestCaller>();
    }



    /// <summary>
    /// The mode <see cref="ModeKey"/> names; <see cref="SignInMode.None"/> when it is not set.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value names no mode, or names <see cref="SignInMode.Local"/> outside Development.</exception>
    internal static SignInMode ModeOf(IConfiguration configuration, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var value = configuration[ModeKey];
        if (string.IsNullOrWhiteSpace(value))
        {
            return SignInMode.None;
        }

        if (!Enum.GetNames<SignInMode>().Contains(value, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"{ModeKey} is '{value}', which is not a sign-in mode. Use None, Local or Entra.");
        }

        var mode = Enum.Parse<SignInMode>(value);
        if (mode == SignInMode.Local && !environment.IsDevelopment())
        {
            throw new InvalidOperationException($"{ModeKey} is Local, which only a Development environment may use; this environment is {environment.EnvironmentName}.");
        }

        return mode;
    }
}
