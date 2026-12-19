using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Business.Searches;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The search endpoints call the service that gives each listed search its last run, over the
/// search service (Barefoot#73). No connection is opened.
/// </summary>
public sealed class ApiServicesSearchListTests
{
    [Fact]
    public async Task AddBarefoot_when_a_request_asks_for_the_search_service_gives_the_one_that_adds_last_runs()
    {
        await using var app = ApiHost.Create(["--environment=Production", "--ConnectionStrings:Barefoot=Server=db.example"]);
        using var scope = app.Services.CreateScope();

        Assert.IsType<SearchListService>(scope.ServiceProvider.GetRequiredService<ISearchService>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<SearchService>());
    }
}
