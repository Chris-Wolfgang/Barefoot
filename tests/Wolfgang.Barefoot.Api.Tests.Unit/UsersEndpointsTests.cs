using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Access;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Users;
using Wolfgang.Barefoot.Contracts.Users;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Keys;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.Core.Users;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The reads of <c>/users</c> (Barefoot#120): what each route declares, and what its handler answers
/// through the real <see cref="UserService"/> over a store in memory.
/// </summary>
public sealed class UsersEndpointsTests
{
    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000002");

    private static readonly Guid Kim = Guid.Parse("40000000-0000-4000-8000-000000000003");

    private readonly InMemoryUserStore _store = new();

    private readonly TestCaller _caller = new() { PersonId = Pat, Roles = [AppRoles.Admin] };



    [Theory]
    [InlineData("/users", UsersEndpoints.ListOperationId, "users.manage")]
    [InlineData("/users/me", UsersEndpoints.GetCurrentOperationId, "own.read")]
    [InlineData("/users/{id:guid}", UsersEndpoints.GetOperationId, "users.manage")]
    public async Task MapUsers_when_the_api_is_built_maps_each_route_under_the_prefix_with_its_permission
    (
        string route,
        string operationId,
        string permission
    )
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, ApiHost.RoutePrefix + route, StringComparison.Ordinal));

        Assert.Equal(operationId, endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()!.EndpointName);
        Assert.Equal(["Users"], endpoint.Metadata.GetMetadata<ITagsMetadata>()!.Tags);
        Assert.Equal([PermissionPolicies.Prefix + permission], endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(data => data.Policy));
        Assert.Equal(["GET"], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
    }



    [Fact]
    public async Task List_when_people_have_signed_in_answers_a_page_narrowed_by_the_query()
    {
        Put(Pat, "Pat Example");
        Put(Kim, "Kim Example");
        await using var app = App();

        var (status, body, _) = await CallAsync(app, "/users", context => context.Request.QueryString = new QueryString("?find=kim&size=5&sort=name"));

        Assert.Equal(StatusCodes.Status200OK, status);
        using var page = JsonDocument.Parse(body);
        Assert.Equal(Kim, page.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(1, page.RootElement.GetProperty("totalCount").GetInt32());
    }



    [Fact]
    public async Task List_when_only_those_who_can_own_a_search_are_asked_for_answers_an_empty_page()
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, body, _) = await CallAsync(app, "/users", context => context.Request.QueryString = new QueryString("?canOwnSearchOnly=true"));

        Assert.Equal(StatusCodes.Status200OK, status);
        using var page = JsonDocument.Parse(body);
        Assert.Equal(0, page.RootElement.GetProperty("totalCount").GetInt32());
    }



    [Fact]
    public async Task GetCurrent_when_the_caller_has_signed_in_answers_their_row_with_its_ETag()
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, body, headers) = await CallAsync(app, "/users/me");

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"1\"", headers.ETag.ToString());
        using var user = JsonDocument.Parse(body);
        Assert.Equal("Pat Example", user.RootElement.GetProperty("displayName").GetString());
    }



    [Fact]
    public async Task Get_when_the_person_has_signed_in_answers_their_row_with_its_ETag()
    {
        Put(Kim, "Kim Example");
        await using var app = App();

        var (status, body, headers) = await CallAsync(app, "/users/{id:guid}", context => context.Request.RouteValues["id"] = Kim.ToString());

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"1\"", headers.ETag.ToString());
        using var user = JsonDocument.Parse(body);
        Assert.Equal(Kim, user.RootElement.GetProperty("id").GetGuid());
    }



    [Theory]
    [InlineData("\"1\"")]
    [InlineData("\"7\", \"1\"")]
    [InlineData("W/\"1\"")]
    [InlineData("*")]
    public async Task GetCurrent_when_the_caller_holds_the_version_answers_304_without_a_body(string ifNoneMatch)
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, body, headers) = await CallAsync(app, "/users/me", context => context.Request.Headers.IfNoneMatch = ifNoneMatch);

        Assert.Equal(StatusCodes.Status304NotModified, status);
        Assert.Empty(body);
        Assert.Equal("\"1\"", headers.ETag.ToString());
    }



    [Fact]
    public async Task GetCurrent_when_the_caller_holds_another_version_answers_the_row()
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, _, _) = await CallAsync(app, "/users/me", context => context.Request.Headers.IfNoneMatch = "\"2\"");

        Assert.Equal(StatusCodes.Status200OK, status);
    }



    [Fact]
    public async Task Get_when_nobody_with_that_id_has_signed_in_throws_not_found()
    {
        await using var app = App();

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>(() => CallAsync(app, "/users/{id:guid}", context => context.Request.RouteValues["id"] = Kim.ToString()));

        Assert.Same(UserErrors.NotFound, thrown.Code);
    }



    private void Put(Guid oid, string name)
    {
        _store.Put
        (
            new StoredUser
            {
                Oid = oid,
                DisplayName = name,
                Email = "someone@example.com",
                Role = UserRole.Viewer,
                LastSeenUtc = TestClock.DefaultStart,
                DefaultAdultCount = 2,
                DefaultChildCount = 0,
                DefaultInfantCount = 0,
                Version = 1,
                ActiveSearchCount = 0,
            }
        );
    }



    private WebApplication App()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IUserStore>(_store);
        builder.Services.AddSingleton<ISettings, InMemorySettings>();
        builder.Services.AddSingleton<TimeProvider>(TestClock.Create());
        builder.Services.AddSingleton<ICaller>(_caller);
        builder.Services.AddSingleton<ICallerIdentity>(_caller);
        builder.Services.AddScoped<UserAccounts>();
        builder.Services.AddScoped<IUserService, UserService>();
        var app = builder.Build();
        app.MapUsers();

        return app;
    }



    private static async Task<(int Status, string Body, IHeaderDictionary Headers)> CallAsync
    (
        WebApplication app,
        string route,
        Action<HttpContext>? prepare = null
    )
    {
        using var scope = app.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();
        prepare?.Invoke(context);

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, route, StringComparison.Ordinal));
        await endpoint.RequestDelegate!(context);

        context.Response.Body.Position = 0;

        return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync(), context.Response.Headers);
    }
}
