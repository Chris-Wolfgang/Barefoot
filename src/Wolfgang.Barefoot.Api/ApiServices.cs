using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolfgang.Barefoot.Api.Compression;
using Wolfgang.Barefoot.Api.CrossOrigin;
using Wolfgang.Barefoot.Api.Data;
using Wolfgang.Barefoot.Api.Digests;
using Wolfgang.Barefoot.Api.Mail;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Business.Dashboard;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Issues;
using Wolfgang.Barefoot.Business.PriceHistory;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Business.SystemStatus;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Dashboard;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.PriceHistory;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.Data.Catalog;
using Wolfgang.Barefoot.Data.Dashboard;
using Wolfgang.Barefoot.Data.Digests;
using Wolfgang.Barefoot.Data.Issues;
using Wolfgang.Barefoot.Data.PriceHistory;
using Wolfgang.Barefoot.Data.Results;
using Wolfgang.Barefoot.Data.Runs;
using Wolfgang.Barefoot.Data.Searches;
using Wolfgang.Barefoot.Data.Settings;
using Wolfgang.Barefoot.Data.SystemStatus;
using Wolfgang.Barefoot.Data.Users;

namespace Wolfgang.Barefoot.Api;

/// <summary>
/// The one composition root of the API (ADR 0002): the stores of the Data layer behind their Core
/// interfaces, and the Business services the endpoints call. Each is scoped to a request, as the
/// <see cref="Wolfgang.Barefoot.Data.BarefootDbContext"/> they share is; the setting cache, the
/// session cache and the registry of settings live for the life of the host.
/// </summary>
internal static class ApiServices
{
    /// <summary>
    /// Registers the system clock, the database (<see cref="ApiDatabase.AddDatabase"/>), and the
    /// stores and services of the endpoints the API maps.
    /// </summary>
    /// <remarks>
    /// The clock is added only when nothing has registered a <see cref="TimeProvider"/> yet, so a
    /// test host that brings its own keeps it (Barefoot#888).
    /// </remarks>
    public static IServiceCollection AddBarefoot(this WebApplicationBuilder builder)
    {
        builder.AddDatabase();

        var services = builder.Services;

        return services
            .AddSystemClock()
            .AddReadiness()
            .AddDigests()
            .AddMail()
            .AddCrossOrigin()
            .AddApiResponseCompression()
            .AddSettings()
            .AddScoped<IUserStore, UserStore>()
            .AddScoped<UserAccounts>()
            .AddScoped<IUserService, UserService>()
            .AddSingleton<SessionCache>()
            .AddScoped<ISessionValidity, CachedSessionValidity>()
            .AddScoped<ISearchStore, SearchStore>()
            .AddSearches()
            .AddSearchPreview()
            .AddScoped<IRecipientStore, RecipientStore>()
            .AddScoped<RecipientBook>()
            .AddScoped<IDeliveryStore, DeliveryStore>()
            .AddScoped<DeliveryIssues>()
            .AddScoped<DigestSending>()
            .AddScoped<DigestResend>()
            .AddScoped<DigestContent>()
            .AddScoped<ICatalogStore, CatalogStore>()
            .AddScoped<ICatalogService, CatalogService>()
            .AddScoped<IReferenceDataStore, ReferenceDataStore>()
            .AddScoped<ReferenceData>()
            .AddScoped<AirportZones>()
            .AddScoped<IVocabularyStore, VocabularyStore>()
            .AddScoped<VocabularyAges>()
            .AddScoped<IRunMonitorStore, RunMonitorStore>()
            .AddScoped<IRunMonitorService, RunMonitorService>()
            .AddScoped<ISystemStatusStore, SystemStatusStore>()
            .AddScoped<SystemDashboard>()
            .AddScoped<IRunStore, RunStore>()
            .AddScoped<RunClaims>()
            .AddScoped<RunResults>()
            .AddScoped<IRunNoticeStore, RunNoticeStore>()
            .AddScoped<IIssueStore, IssueStore>()
            .AddScoped<IIssueService, IssueService>()
            .AddScoped<RunNotices>()
            .AddScoped<RunStarter>()
            .AddScoped<RunEnding>()
            .AddScoped<IDigestSource, DigestSource>()
            .AddScoped<IResultStore, ResultStore>()
            .AddScoped<IResultService, ResultService>()
            .AddScoped<IDashboardStore, DashboardStore>()
            .AddScoped<IDashboardService, DashboardService>()
            .AddScoped<IPriceHistoryStore, PriceHistoryStore>()
            .AddScoped<IPriceHistoryService, PriceHistoryService>()
            .AddScoped<DigestList>();
    }



    /// <summary>
    /// Registers the system clock unless a <see cref="TimeProvider"/> is already
    /// registered: the database, readiness and mail resolve the clock, and the API must not rely on
    /// the sign-in to have added one (Barefoot#888).
    /// </summary>
    private static IServiceCollection AddSystemClock(this IServiceCollection services)
    {
#pragma warning disable RS0030 // Only the composition root names the system clock; the database, readiness and mail take what they are handed.
        services.TryAddSingleton(TimeProvider.System);
#pragma warning restore RS0030

        return services;
    }



    /// <summary>
    /// Registers the service the search endpoints call: <see cref="SearchService"/>, behind the one
    /// that gives each listed search its last run (<see cref="SearchListService"/>; Barefoot#73).
    /// </summary>
    private static IServiceCollection AddSearches(this IServiceCollection services)
    {
        return services
            .AddScoped<SearchBook>()
            .AddScoped<SearchLifecycle>()
            .AddScoped<SearchService>()
            .AddScoped<ISearchService, SearchListService>();
    }



    /// <summary>
    /// Registers the settings of ADR 0011: the cache that lives for the life of the host, the store
    /// and the reader behind it, the registry of keys, and the service the endpoints call.
    /// </summary>
    private static IServiceCollection AddSettings(this IServiceCollection services)
    {
        return services
            .AddSingleton<SettingCache>()
            .AddScoped<ISettingStore, SettingStore>()
            .AddScoped<ISettings, CachedSettings>()
            .AddSingleton(BarefootSettings.Registry)
            .AddScoped<ISettingService, SettingService>();
    }



    /// <summary>Registers what <c>POST /searches/preview</c> reads (Barefoot#69).</summary>
    private static IServiceCollection AddSearchPreview(this IServiceCollection services)
    {
        return services
            .AddScoped<ISearchPreviewStore, SearchPreviewStore>()
            .AddScoped<ISearchPreviewService, SearchPreview>();
    }
}
