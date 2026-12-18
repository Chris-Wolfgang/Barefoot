using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Api.Endpoints;
using Wolfgang.Barefoot.Business.Catalog;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Core.Access;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// <c>GET /vocabulary</c> answers one page of the room vocabulary values, found by text, as the
/// other lists of reference data do.
/// </summary>
public sealed class ReferenceDataVocabularyPageTests
{
    private static readonly DateTimeOffset Seen = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);



    [Fact]
    public async Task ListVocabularyAsync_when_given_a_page_and_text_gives_that_page_of_the_matching_values()
    {
        var first = await ReferenceDataEndpoints.ListVocabularyAsync(Vocabulary(), kind: null, find: "E", after: null, before: null, sort: "-value", size: 1, CancellationToken.None);
        var next = await ReferenceDataEndpoints.ListVocabularyAsync(Vocabulary(), kind: null, find: "E", after: first.NextCursor, before: null, sort: "-value", size: 1, CancellationToken.None);
        var back = await ReferenceDataEndpoints.ListVocabularyAsync(Vocabulary(), kind: null, find: "E", after: null, before: next.PreviousCursor, sort: "-value", size: 1, CancellationToken.None);

        Assert.Equal(["Oceanview"], first.Items.Select(value => value.Value));
        Assert.Equal(2, first.TotalCount);
        Assert.Equal(["Garden view"], next.Items.Select(value => value.Value));
        Assert.Equal(["Oceanview"], back.Items.Select(value => value.Value));
    }



    [Fact]
    public async Task Get_when_the_query_names_kind_find_and_size_binds_them()
    {
        var builder = WebApplication.CreateBuilder();
        builder
            .Services
            .AddSingleton(new ReferenceData(new InMemoryReferenceDataStore()))
            .AddSingleton(Vocabulary())
            .AddSingleton<ICaller>(new TestCaller { Roles = [AppRoles.Viewer] });
        await using var app = builder.Build();
        app.MapReferenceData();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        httpContext.Request.QueryString = new QueryString("?kind=RoomView&find=VIEW&size=1");
        httpContext.Response.Body = new MemoryStream();

        var endpoint = ((IEndpointRouteBuilder)app)
            .DataSources
            .Single()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Single(candidate => string.Equals(candidate.RoutePattern.RawText, "/vocabulary", StringComparison.Ordinal));
        await endpoint.RequestDelegate!(httpContext);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        httpContext.Response.Body.Position = 0;
        var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
        Assert.Contains("\"value\":\"Garden view\"", body, StringComparison.Ordinal);
        Assert.Contains("\"totalCount\":2", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Oceanview", body, StringComparison.Ordinal);
    }



    private static VocabularyAges Vocabulary()
    {
        var store = new InMemoryVocabularyStore();
        store.Hold(new SeenVocabularyValue(new Guid("00000000-0000-0000-0000-000000000021"), VocabularyKind.RoomLevel, "Club", Seen));
        store.Hold(new SeenVocabularyValue(new Guid("00000000-0000-0000-0000-000000000022"), VocabularyKind.RoomView, "Oceanview", Seen));
        store.Hold(new SeenVocabularyValue(new Guid("00000000-0000-0000-0000-000000000023"), VocabularyKind.RoomView, "Garden view", Seen));

        return new VocabularyAges(store, new InMemorySettings());
    }
}
