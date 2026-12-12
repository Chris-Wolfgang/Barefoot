using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Results;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Digests;
using Wolfgang.Barefoot.Core.Results;
using Wolfgang.Barefoot.Core.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /flight-sets/{flightSetId}/options</c> answers with one page of the round trips that
/// <see cref="IResultService"/> gives (Barefoot#97).
/// </summary>
public sealed class ResultFlightOptionsEndpointTests
{
    private const string Route = "/flight-sets/{flightSetId:guid}/options";

    private static readonly Guid Pat = Guid.Parse("40000000-0000-4000-8000-000000000001");

    private static readonly Guid Mine = Guid.Parse("40000000-0000-4000-8000-000000000010");

    private static readonly Guid FromHome = Guid.Parse("80000000-0000-4000-8000-000000000001");

    private static readonly Guid Cheap = Guid.Parse("90000000-0000-4000-8000-000000000001");

    private static readonly Guid Dear = Guid.Parse("90000000-0000-4000-8000-000000000002");



    [Fact]
    public async Task ListFlightOptions_when_no_size_is_named_answers_with_a_page_the_setting_long()
    {
        var body = await CallAsync(query: "");

        Assert.Contains($"\"id\":\"{Cheap}\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain($"\"id\":\"{Dear}\"", body, StringComparison.Ordinal);
        Assert.Contains("\"totalCount\":2", body, StringComparison.Ordinal);
        Assert.Contains("\"flightNumber\":\"EX123\"", body, StringComparison.Ordinal);
    }



    [Fact]
    public async Task ListFlightOptions_when_a_size_and_a_sort_are_named_passes_them()
    {
        var body = await CallAsync(query: "?size=2&sort=-fareAmount");

        Assert.True(body.IndexOf(Dear.ToString(), StringComparison.Ordinal) < body.IndexOf(Cheap.ToString(), StringComparison.Ordinal));
    }



    private static async Task<string> CallAsync(string query)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IResultService>(Service());
        await using var app = builder.Build();
        app.MapResults();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.RouteValues["flightSetId"] = FromHome.ToString();
        httpContext.Request.QueryString = new QueryString(query.Length == 0 ? null : query);
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, Route, StringComparison.Ordinal));
        await endpoint.RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;

        return await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
    }



    private static ResultService Service()
    {
        var store = new InMemoryResultStore();
        store.HoldSearch(Mine, Pat);
        store.HoldFlightSet(FromHome, Mine, [Option(Dear, 1400m), Option(Cheap, 1100m)]);

        var settings = new InMemorySettings();
        settings.Set(ResultSettings.FlightOptionsPageSize, 1);

        return new ResultService(store, new InMemoryDigestSource(), new TestCaller { PersonId = Pat, Roles = [AppRoles.Editor] }, settings);
    }



    private static StoredFlightOption Option(Guid id, decimal fare)
    {
        var way = new StoredFlightDirection
        (
            [
                new StoredFlightLeg
                (
                    new FoundLeg(new DateOnly(2027, 1, 9), new TimeOnly(8, 0), "AAA", DepartureTimeZoneId: null, new TimeOnly(11, 35), "GGG", ArrivalTimeZoneId: null, IsOvernight: false),
                    "Example Air",
                    "EX123",
                    "Example Regional",
                    "Main Cabin"
                ),
            ],
            IsOvernight: false
        );

        return new StoredFlightOption(id, fare, way, way);
    }
}
