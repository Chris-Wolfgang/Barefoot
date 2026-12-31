using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Validators;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Access;

/// <summary>
/// <c>Auth:Mode</c> <c>Entra</c> is a mode any environment may use, and it needs the keys of the API's
/// app registration: without one the API does not start, and says which (ADR 0005; Barefoot#58).
/// </summary>
[Collection(EntraSignInCollection.Name)]
public sealed class EntraSignInTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void ModeOf_when_Entra_is_Entra_in_any_environment(string environment)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new KeyValuePair<string, string?>(SignIn.ModeKey, "Entra")])
            .Build();

        Assert.Equal(SignInMode.Entra, SignIn.ModeOf(configuration, new HostingEnvironment { EnvironmentName = environment }));
    }



    [Theory]
    [InlineData("Instance")]
    [InlineData("TenantId")]
    [InlineData("ClientId")]
    [InlineData("Audience")]
    public void RequireKeys_when_a_key_is_blank_throws_naming_it(string key)
    {
        var values = EntraTokens
            .Settings
            .Where(pair => !string.Equals(pair.Key, $"AzureAd:{key}", StringComparison.Ordinal))
            .Append(new KeyValuePair<string, string?>($"AzureAd:{key}", " "));

        var thrown = Assert.Throws<InvalidOperationException>(() => EntraSignIn.RequireKeys(Section(values)));

        Assert.Equal
        (
            $"Auth:Mode is Entra, which needs AzureAd:{key}. Set them from the API's app registration.",
            thrown.Message
        );
    }



    [Fact]
    public void RequireKeys_when_every_key_is_missing_names_them_all()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => EntraSignIn.RequireKeys(Section([])));

        Assert.Equal
        (
            "Auth:Mode is Entra, which needs AzureAd:Instance, AzureAd:TenantId, AzureAd:ClientId, AzureAd:Audience. Set them from the API's app registration.",
            thrown.Message
        );
    }



    [Fact]
    public void RequireKeys_when_every_key_is_set_passes()
    {
        Assert.Null(Record.Exception(() => EntraSignIn.RequireKeys(Section(EntraTokens.Settings))));
    }



    [Fact]
    public void AddSignIn_when_Entra_lacks_a_key_does_not_start()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection([new KeyValuePair<string, string?>(SignIn.ModeKey, "Entra")]);

        var thrown = Assert.Throws<InvalidOperationException>(builder.AddSignIn);

        Assert.StartsWith("Auth:Mode is Entra, which needs AzureAd:Instance", thrown.Message, StringComparison.Ordinal);
    }



    [Fact]
    public async Task Create_when_Entra_and_no_token_answers_a_guarded_endpoint_with_the_problem_of_401()
    {
        await using var app = ApiHost.Create
        (
            [
                "--Auth:Mode=Entra",
                "--environment=Production",
                .. EntraTokens.Settings.Select(pair => $"--{pair.Key}={pair.Value}"),
            ]
        );
        app.MapGet("/probe", () => Results.Ok()).RequireAuthorization();
        var probe = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(endpoint => string.Equals(endpoint.RoutePattern.RawText, "/probe", StringComparison.Ordinal));
        app.Run(context => probe.RequestDelegate!(context));

        using var scope = app.Services.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, TraceIdentifier = "call-1" };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = "/probe";
        httpContext.Response.Body = new MemoryStream();
        httpContext.SetEndpoint(probe);

        await ((IApplicationBuilder)app).Build()(httpContext);

        Assert.Equal(StatusCodes.Status401Unauthorized, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NotSignedIn, ProblemExceptionHandler.TraceIdOf(httpContext)),
            await ProblemBody.ReadAsync(httpContext)
        );
    }



    [Fact]
    public async Task AddEntraSignIn_when_added_makes_the_one_scheme_a_bearer_scheme()
    {
        await using var app = EntraTokens.Build();

        var scheme = await app
            .Services
            .GetRequiredService<IAuthenticationSchemeProvider>()
            .GetDefaultAuthenticateSchemeAsync();

        Assert.Equal(SignInHandler.SchemeName, scheme?.Name);
        Assert.Equal(typeof(JwtBearerHandler), scheme?.HandlerType);
    }



    [Fact]
    public async Task AddEntraSignIn_when_added_checks_the_tenant_of_every_token_with_the_Entra_issuer_validator()
    {
        await using var app = EntraTokens.BuildAsAdded();

        var options = app
            .Services
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(SignInHandler.SchemeName);

        Assert.True(options.TokenValidationParameters.ValidateIssuer);
        Assert.IsType<AadIssuerValidator>(options.TokenValidationParameters.IssuerValidator?.Target);
    }



    [Fact]
    public void AddEntraSignIn_when_a_part_is_missing_throws()
    {
        var authentication = new ServiceCollection().AddAuthentication();

        Assert.Throws<ArgumentNullException>("authentication", () => EntraSignIn.AddEntraSignIn(null!, Section([])));
        Assert.Throws<ArgumentNullException>("configuration", () => authentication.AddEntraSignIn(null!));
        Assert.Throws<ArgumentNullException>("section", () => EntraSignIn.RequireKeys(null!));
        Assert.Throws<ArgumentNullException>("options", () => EntraSignIn.KeepClaimNames(null!));
    }



    private static IConfigurationSection Section(IEnumerable<KeyValuePair<string, string?>> values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build()
            .GetSection(EntraSignIn.SectionName);
    }
}
