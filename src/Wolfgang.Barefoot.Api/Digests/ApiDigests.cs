using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Data.Digests;

namespace Wolfgang.Barefoot.Api.Digests;

/// <summary>
/// How the API makes a search's digest when a run completes the search (DESIGN §9; ADR 0006): its
/// <see cref="DigestOptions"/>, its links into the web UI, what every digest has in common, and the
/// service that builds and stores it.
/// </summary>
internal static class ApiDigests
{
    /// <summary>The line under the product's name, wherever it appears (ADR 0009).</summary>
    public const string Tagline = "for Sandals & Beaches resorts";

    /// <summary>The most room cards a resort's section of a digest shows.</summary>
    public const int MaxRoomsPerResort = 5;



    /// <summary>
    /// Binds and validates <see cref="DigestOptions"/> (checked when the host starts) and registers
    /// the digest links, the <see cref="DigestLayout"/>, the stored digests and
    /// <see cref="SearchCompletion"/>, with <see cref="SearchRunTotals"/> that stores a completed search's totals.
    /// </summary>
    /// <param name="services">The services of the host.</param>
    public static IServiceCollection AddDigests(this IServiceCollection services)
    {
        // AddOptions refuses a missing collection, naming it.
        services
            .AddOptions<DigestOptions>()
            .BindConfiguration(DigestOptions.SectionName)
            .ValidateOnStart();

        return services
            .AddSingleton<IValidateOptions<DigestOptions>, DigestOptionsValidator>()
            .AddSingleton<IDigestLinks, WebUiDigestLinks>()
            .AddSingleton(LayoutOf)
            .AddScoped<IDigestStore, DigestStore>()
            .AddScoped<SearchCompletion>()
            .AddScoped<SearchRunTotals>();
    }



    private static DigestLayout LayoutOf(IServiceProvider services)
    {
        var options = services.GetRequiredService<IOptions<DigestOptions>>().Value;

        return new DigestLayout(options.ProductName, Tagline, MaxRoomsPerResort);
    }
}
