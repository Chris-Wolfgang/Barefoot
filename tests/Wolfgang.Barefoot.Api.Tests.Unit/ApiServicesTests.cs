using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Business.Digests;
using Wolfgang.Barefoot.Business.Runs;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Business.Settings;
using Wolfgang.Barefoot.Business.SystemStatus;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Issues;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Runs;
using Wolfgang.Barefoot.Core.Searches;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Core.Users;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>The composition root as <see cref="ApiHost.Create"/> builds it. No connection is opened.</summary>
public sealed class ApiServicesTests
{
    [Theory]
    [InlineData(typeof(IResultService))]
    [InlineData(typeof(IResultStore))]
    [InlineData(typeof(IDigestSource))]
    [InlineData(typeof(ISearchService))]
    [InlineData(typeof(SearchBook))]
    [InlineData(typeof(SearchLifecycle))]
    [InlineData(typeof(ISearchStore))]
    [InlineData(typeof(IUserStore))]
    [InlineData(typeof(IUserService))]
    [InlineData(typeof(UserAccounts))]
    [InlineData(typeof(ICallerIdentity))]
    [InlineData(typeof(ISettingStore))]
    [InlineData(typeof(ISettings))]
    [InlineData(typeof(IRecipientStore))]
    [InlineData(typeof(RecipientBook))]
    [InlineData(typeof(IDeliveryStore))]
    [InlineData(typeof(DigestContent))]
    [InlineData(typeof(ReferenceData))]
    [InlineData(typeof(IReferenceDataStore))]
    [InlineData(typeof(VocabularyAges))]
    [InlineData(typeof(IVocabularyStore))]
    [InlineData(typeof(ISettingService))]
    [InlineData(typeof(IRunMonitorService))]
    [InlineData(typeof(IRunMonitorStore))]
    [InlineData(typeof(ISystemStatusStore))]
    [InlineData(typeof(SystemDashboard))]
    [InlineData(typeof(IRunStore))]
    [InlineData(typeof(RunClaims))]
    [InlineData(typeof(RunResults))]
    [InlineData(typeof(IRunNoticeStore))]
    [InlineData(typeof(IIssueStore))]
    [InlineData(typeof(IIssueService))]
    [InlineData(typeof(RunNotices))]
    [InlineData(typeof(RunStarter))]
    [InlineData(typeof(RunEnding))]
    [InlineData(typeof(DigestList))]
    [InlineData(typeof(IDigestStore))]
    [InlineData(typeof(SearchCompletion))]
    [InlineData(typeof(DeliveryIssues))]
    [InlineData(typeof(DigestSending))]
    [InlineData(typeof(DigestResend))]
    [InlineData(typeof(ICatalogStore))]
    [InlineData(typeof(ICatalogService))]
    public async Task AddBarefoot_when_a_request_asks_for_a_service_gives_one_per_request(Type service)
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        using var first = app.Services.CreateScope();
        using var second = app.Services.CreateScope();

        var once = first.ServiceProvider.GetRequiredService(service);

        Assert.Same(once, first.ServiceProvider.GetRequiredService(service));
        Assert.NotSame(once, second.ServiceProvider.GetRequiredService(service));
    }



    [Fact]
    public async Task AddBarefoot_when_called_shares_the_system_clock_and_one_setting_cache()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        using var first = app.Services.CreateScope();
        using var second = app.Services.CreateScope();

        // TimeProvider.System is banned outside a composition root, so the test names its type.
        Assert.Equal("SystemTimeProvider", app.Services.GetRequiredService<TimeProvider>().GetType().Name);
        Assert.Same(app.Services.GetRequiredService<TimeProvider>(), first.ServiceProvider.GetRequiredService<TimeProvider>());
        Assert.Same(first.ServiceProvider.GetRequiredService<SettingCache>(), second.ServiceProvider.GetRequiredService<SettingCache>());
    }



    [Fact]
    public void AddBarefoot_when_given_no_builder_throws()
    {
        Assert.Throws<ArgumentNullException>("builder", () => ApiServices.AddBarefoot(null!));
    }
}
