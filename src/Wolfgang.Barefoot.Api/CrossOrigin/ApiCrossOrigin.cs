using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.CrossOrigin;

/// <summary>
/// The API's CORS allow-list (Barefoot#140): one default policy, for the origins of
/// <see cref="CrossOriginOptions"/>, any header and any method.
/// </summary>
internal static class ApiCrossOrigin
{
    /// <summary>
    /// Binds <see cref="CrossOriginOptions"/>, checked by <see cref="CrossOriginOptionsValidator"/>
    /// when the host starts, and makes the default CORS policy from it.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddCrossOrigin(this IServiceCollection services)
    {
        services
            .AddOptions<CrossOriginOptions>()
            .BindConfiguration(CrossOriginOptions.SectionName)
            .ValidateOnStart();

        services
            .AddOptions<CorsOptions>()
            .Configure<IOptions<CrossOriginOptions>>
            (
                (cors, origins) => cors.AddDefaultPolicy
                (
                    policy => policy
                        .WithOrigins([.. origins.Value.AllowedOrigins])
                        .AllowAnyHeader()
                        .AllowAnyMethod()
                )
            );

        return services
            .AddSingleton<IValidateOptions<CrossOriginOptions>, CrossOriginOptionsValidator>()
            .AddCors();
    }
}
