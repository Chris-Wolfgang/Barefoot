using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.ApiClient;

namespace Wolfgang.Barefoot.Web.ApiAccess;

/// <summary>
/// Registers the way the web host reaches the API: one <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> per circuit,
/// over a named <see cref="HttpClient"/> on the address of <see cref="ApiOptions"/> (ADR 0002, ADR 0010).
/// </summary>
internal static class WebApi
{
    /// <summary>The name of the <see cref="HttpClient"/> the client sends with.</summary>
    internal const string HttpClientName = "Barefoot.Api";



    /// <summary>
    /// Binds <see cref="ApiOptions"/>, checked by <see cref="ApiOptionsValidator"/> when the host
    /// starts, and registers the client. The client waits on the <see cref="TimeProvider"/> the host
    /// registers. A token provider registered before this call is kept; otherwise the client sends no
    /// token (<see cref="NoSignIn"/>).
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddBarefootApi(this IServiceCollection services)
    {
        services
            .AddOptions<ApiOptions>()
            .BindConfiguration(ApiOptions.SectionName)
            .ValidateOnStart();

        services
            .AddHttpClient
            (
                HttpClientName,
                (provider, http) => http.BaseAddress = provider
                    .GetRequiredService<IOptions<ApiOptions>>()
                    .Value
                    .BaseAddress()
            );

        services.TryAddSingleton<ITokenProvider>(NoSignIn.Instance);

        return services
            .AddSingleton<IValidateOptions<ApiOptions>, ApiOptionsValidator>()
            .AddScoped
            (
                provider => ApiClient.ApiClient.Create
                (
                    provider
                        .GetRequiredService<IHttpClientFactory>()
                        .CreateClient(HttpClientName),
                    provider.GetRequiredService<ITokenProvider>(),
                    provider.GetRequiredService<TimeProvider>()
                )
            );
    }
}
