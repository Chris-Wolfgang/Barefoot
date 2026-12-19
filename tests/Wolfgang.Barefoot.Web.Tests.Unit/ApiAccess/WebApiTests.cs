using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.TestKit;
using Wolfgang.Barefoot.Web.ApiAccess;

namespace Wolfgang.Barefoot.Web.Tests.Unit.ApiAccess;

/// <summary>
/// <see cref="WebApi.AddBarefootApi"/>: one client per scope, on the configured address, checked when
/// the options are first read.
/// </summary>
public sealed class WebApiTests
{
    [Fact]
    public void AddBarefootApi_when_the_address_is_set_sends_to_it_ending_in_a_slash()
    {
        using var provider = Provider("https://api.example.com/barefoot");

        var http = provider
            .GetRequiredService<IHttpClientFactory>()
            .CreateClient(WebApi.HttpClientName);

        Assert.Equal(new Uri("https://api.example.com/barefoot/"), http.BaseAddress);
    }



    [Fact]
    public void AddBarefootApi_when_resolved_gives_one_client_per_scope()
    {
        using var provider = Provider("https://api.example.com/");
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();

        var client = first.ServiceProvider.GetRequiredService<ApiClient.ApiClient>();

        Assert.Same(client, first.ServiceProvider.GetRequiredService<ApiClient.ApiClient>());
        Assert.NotSame(client, second.ServiceProvider.GetRequiredService<ApiClient.ApiClient>());
    }



    [Fact]
    public void AddBarefootApi_when_no_token_provider_is_registered_sends_no_token()
    {
        using var provider = Provider("https://api.example.com/");

        Assert.Same(NoSignIn.Instance, provider.GetRequiredService<ITokenProvider>());
    }



    [Fact]
    public void AddBarefootApi_when_a_token_provider_is_registered_keeps_it()
    {
        var tokens = new FixedTokenProvider("token");
        var services = new ServiceCollection()
            .AddSingleton<ITokenProvider>(tokens);

        using var provider = Provider("https://api.example.com/", services);

        Assert.Same(tokens, provider.GetRequiredService<ITokenProvider>());
    }



    [Fact]
    public void AddBarefootApi_when_the_address_is_missing_refuses_the_options_naming_the_key()
    {
        using var provider = Provider(null);

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ApiOptions>>().Value);

        Assert.Contains(ApiOptions.BaseUrlKey, exception.Message, StringComparison.Ordinal);
    }



    private static ServiceProvider Provider(string? baseUrl, IServiceCollection? services = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(ApiOptions.BaseUrlKey, baseUrl)])
            .Build();

        return (services ?? new ServiceCollection())
            .AddSingleton<IConfiguration>(configuration)
            .AddSingleton<TimeProvider>(TestClock.Create())
            .AddBarefootApi()
            .BuildServiceProvider();
    }
}
