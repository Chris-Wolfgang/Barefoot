using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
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
    public async Task MapUsers_when_the_api_is_built_maps_each_read_under_the_prefix_with_its_permission
    (
        string route,
        string operationId,
        string permission
    )
    {
        await AssertMappedAsync(route, "GET", operationId, permission);
    }



    [Theory]
    [InlineData("/users/me/sign-in", "POST", UsersEndpoints.SignInOperationId, "own.read")]
    [InlineData("/users/me/terms", "POST", UsersEndpoints.AcceptDisclaimerOperationId, "own.read")]
    [InlineData("/users/me/profile", "PUT", UsersEndpoints.UpdateProfileOperationId, "own.read")]
    [InlineData("/users/{id:guid}/sign-out-everywhere", "POST", UsersEndpoints.SignOutEverywhereOperationId, "users.manage")]
    public async Task MapUsers_when_the_api_is_built_maps_each_change_under_the_prefix_with_its_permission
    (
        string route,
        string method,
        string operationId,
        string permission
    )
    {
        await AssertMappedAsync(route, method, operationId, permission);
    }



    private static async Task AssertMappedAsync
    (
        string route,
        string method,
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
        Assert.Equal([method], endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods);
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



    [Fact]
    public async Task SignIn_when_the_caller_holds_a_person_role_records_them_and_answers_their_row_with_its_ETag()
    {
        _caller.DisplayName = "Pat Example";
        _caller.Email = "pat@example.com";
        await using var app = App();

        var (status, body, headers) = await CallAsync(app, "/users/me/sign-in");

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"1\"", headers.ETag.ToString());
        using var user = JsonDocument.Parse(body);
        Assert.Equal("Pat Example", user.RootElement.GetProperty("displayName").GetString());
        Assert.Equal(UserRole.Admin, (await _store.FindAsync(Pat, CancellationToken.None))!.Role);
    }



    [Fact]
    public async Task AcceptTerms_when_the_version_is_the_one_in_force_answers_the_row_with_its_new_ETag()
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, body, headers) = await CallAsync(app, "/users/me/terms", context => Json(context, $"{{\"version\":{Terms.CurrentVersion}}}"));

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"2\"", headers.ETag.ToString());
        using var user = JsonDocument.Parse(body);
        Assert.True(user.RootElement.GetProperty("canOwnSearch").GetBoolean());
    }



    [Fact]
    public async Task UpdateProfile_when_If_Match_names_the_version_read_answers_the_changed_row()
    {
        Put(Pat, "Pat Example");
        await using var app = App();

        var (status, body, headers) = await CallAsync
        (
            app,
            "/users/me/profile",
            context =>
            {
                context.Request.Headers.IfMatch = "\"1\"";
                Json(context, "{\"timeZoneId\":\"Europe/London\",\"defaultAdultCount\":3}");
            }
        );

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"2\"", headers.ETag.ToString());
        using var user = JsonDocument.Parse(body);
        Assert.Equal(3, user.RootElement.GetProperty("defaultAdultCount").GetInt32());
    }



    [Fact]
    public async Task SignOutEverywhere_when_If_Match_names_the_version_read_ends_the_sessions()
    {
        Put(Kim, "Kim Example");
        await using var app = App();

        var (status, _, headers) = await CallAsync
        (
            app,
            "/users/{id:guid}/sign-out-everywhere",
            context =>
            {
                context.Request.RouteValues["id"] = Kim.ToString();
                context.Request.Headers.IfMatch = "\"1\"";
            }
        );

        Assert.Equal(StatusCodes.Status200OK, status);
        Assert.Equal("\"2\"", headers.ETag.ToString());
        Assert.Equal(TestClock.DefaultStart, (await _store.FindAsync(Kim, CancellationToken.None))!.SessionsValidAfterUtc);
    }



    [Theory]
    [InlineData(null, "precondition.required")]
    [InlineData(" ", "precondition.required")]
    [InlineData(" * ", "precondition.required")]
    [InlineData("1", "precondition.failed")]
    [InlineData("\"2\"", "precondition.failed")]
    public async Task SignOutEverywhere_when_If_Match_is_missing_or_does_not_name_the_version_is_refused_and_changes_nothing
    (
        string? ifMatch,
        string code
    )
    {
        Put(Kim, "Kim Example");
        await using var app = App();

        var thrown = await Assert.ThrowsAsync<ErrorCodeException>
        (
            () => CallAsync
            (
                app,
                "/users/{id:guid}/sign-out-everywhere",
                context =>
                {
                    context.Request.RouteValues["id"] = Kim.ToString();
                    context.Request.Headers.IfMatch = ifMatch;
                }
            )
        );

        Assert.Equal(code, thrown.Code.Name);
        Assert.Null((await _store.FindAsync(Kim, CancellationToken.None))!.SessionsValidAfterUtc);
    }



    private static void Json(HttpContext context, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        context.Request.ContentType = "application/json";
        context.Request.ContentLength = bytes.Length;
        context.Request.Body = new MemoryStream(bytes);
        context.Features.Set<IHttpRequestBodyDetectionFeature>(new BodySent());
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
        context.Request.Method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0];
        await endpoint.RequestDelegate!(context);

        context.Response.Body.Position = 0;

        return (context.Response.StatusCode, await new StreamReader(context.Response.Body).ReadToEndAsync(), context.Response.Headers);
    }



    /// <summary>What a server says of a request that came with a body: it has one to read.</summary>
    private sealed class BodySent : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }
}
