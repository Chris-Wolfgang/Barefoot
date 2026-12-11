using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Configuration;
using Wolfgang.Barefoot.Api.CrossOrigin;

namespace Wolfgang.Barefoot.Api.Tests.Unit.CrossOrigin;

/// <summary>The CORS allow-list as <see cref="ApiHost.Create"/> registers it (Barefoot#140).</summary>
public sealed class ApiCrossOriginTests
{
    private const string Database = "--ConnectionStrings:Barefoot=Server=db.example";



    [Fact]
    public async Task Create_when_origins_are_configured_allows_them_with_any_header_and_method()
    {
        await using var app = ApiHost.Create(["--environment=Production", Database, "--Cors:AllowedOrigins:0=https://web.example", "--Cors:AllowedOrigins:1=https://admin.example"]);

        var policy = await DefaultPolicyAsync(app.Services);

        Assert.Equal(["https://web.example", "https://admin.example"], policy.Origins);
        Assert.True(policy.AllowAnyHeader);
        Assert.True(policy.AllowAnyMethod);
        Assert.False(policy.SupportsCredentials);
    }



    [Fact]
    public async Task Create_when_no_origin_is_configured_allows_no_origin()
    {
        await using var app = ApiHost.Create(["--environment=Production", Database]);

        var policy = await DefaultPolicyAsync(app.Services);

        Assert.Empty(policy.Origins);
        Assert.False(policy.AllowAnyOrigin);
    }



    [Fact]
    public async Task Create_when_an_entry_is_not_an_origin_is_refused_at_start_naming_the_key()
    {
        await using var app = ApiHost.Create(["--environment=Production", Database, "--Cors:AllowedOrigins:0=https://web.example/"]);

        var thrown = Assert.Throws<OptionsValidationException>(() => app.Services.GetRequiredService<IStartupValidator>().Validate());

        Assert.Contains("Cors:AllowedOrigins holds 'https://web.example/'", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public void Find_when_a_Cors_key_is_misspelt_reports_it_and_not_the_allow_list()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection
            (
                new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["Cors:AllowedOrigins:0"] = "https://web.example",
                    ["Cors:AllowedOrigin"] = "https://web.example",
                }
            )
            .Build();

        Assert.Equal(["Cors:AllowedOrigin"], UnknownConfigurationKeys.Find(configuration));
    }



    [Fact]
    public void AddCrossOrigin_when_given_no_services_throws()
    {
        Assert.Throws<ArgumentNullException>("services", () => ApiCrossOrigin.AddCrossOrigin(null!));
    }



    private static async Task<CorsPolicy> DefaultPolicyAsync(IServiceProvider services)
    {
        var policy = await services
            .GetRequiredService<ICorsPolicyProvider>()
            .GetPolicyAsync(new DefaultHttpContext { RequestServices = services }, policyName: null);

        return Assert.IsType<CorsPolicy>(policy);
    }
}
