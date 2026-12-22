using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Wolfgang.Barefoot.Api.Platform;

/// <summary>
/// Registers <see cref="DatabaseStatusReader"/>, which asks Azure whether the database is awake without
/// waking it (ADR 0001 §5).
/// </summary>
internal static class ApiDatabaseStatus
{
    /// <summary>What the API says when <see cref="DatabaseStatusOptions.ResourceId"/> names no database.</summary>
    internal const string NotADatabase =
        DatabaseStatusOptions.ResourceIdKey + " must be blank or the Azure resource id of a SQL database: /subscriptions/…/providers/Microsoft.Sql/servers/…/databases/…";



    /// <summary>
    /// Binds <see cref="DatabaseStatusOptions"/>, checked when the host starts, and registers the
    /// reader over its own <see cref="HttpClient"/>. A <see cref="TokenCredential"/> registered before
    /// this call is kept; otherwise the API signs in to Azure as <see cref="DefaultAzureCredential"/>
    /// does, which is its managed identity in Azure.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddDatabaseStatus(this IServiceCollection services)
    {
        services
            .AddOptions<DatabaseStatusOptions>()
            .BindConfiguration(DatabaseStatusOptions.SectionName)
            .Validate(options => DatabaseStatusOptions.IsValid(options.ResourceId), NotADatabase)
            .ValidateOnStart();

        services.TryAddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
        services
            .AddHttpClient(nameof(DatabaseStatusReader))
            .AddTypedClient
            (
                (http, provider) => new DatabaseStatusReader
                (
                    http,
                    provider.GetRequiredService<TokenCredential>(),
                    provider.GetRequiredService<IOptions<DatabaseStatusOptions>>(),
                    provider
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger<DatabaseStatusReader>()
                )
            );

        return services;
    }
}
