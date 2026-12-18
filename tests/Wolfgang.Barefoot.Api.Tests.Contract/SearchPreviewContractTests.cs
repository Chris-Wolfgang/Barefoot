using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Entities;
using Wolfgang.Barefoot.Core.Searches;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// <c>POST /searches/preview</c> through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/>
/// to the real host and a database (Barefoot#69; #66 criterion 4).
/// </summary>
public sealed class SearchPreviewContractTests
{
    private static readonly Guid OfflineResortId = new("8e2d5f1a-6c9b-4d3f-a072-4b1c3e5f7a92");



    [Fact]
    public async Task PreviewAsync_when_the_definition_is_valid_answers_the_window_cost_and_offline_resorts_and_stores_nothing()
    {
        await using var host = await ContractHost.StartAsync();
        await host.ChangeDatabaseAsync
        (
            context => context.Resorts.Add
            (
                new Resort
                {
                    Id = OfflineResortId,
                    Code = "RES2",
                    Name = "Example Cove Resort",
                    Brand = Brand.Sandals,
                    Island = "Example Island",
                    FirstSeenUtc = ContractHost.Today,
                }
            )
        );
        var client = host.Client();

        var preview = await client.SearchPreview.PreviewAsync
        (
            SearchContractTests.Winter with { ResortIds = [ContractHost.ResortId, OfflineResortId] },
            CancellationToken.None
        );

        Assert.Equal
        (
            new SearchPreviewResponse
            (
                new DateOnly(2027, 1, 10),
                new DateOnly(2027, 1, 20),
                WindowPassed: false,
                ResortCount: 1,
                CheckInCount: 11,
                RoomLookupCount: 11,
                AirportCount: 0,
                FlightLookupCount: 0,
                SecondsPerLookup: 3.25m,
                EstimatedMinutes: 1,
                preview.OfflineResorts
            ),
            preview
        );
        Assert.Equal(["Example Cove Resort"], preview.OfflineResorts);
        Assert.Equal(0, (await client.Searches.ListAsync(new SearchFilter(), new PageRequest(), CancellationToken.None)).TotalCount);
    }



    [Fact]
    public async Task PreviewAsync_when_a_value_is_wrong_throws_422_with_the_rule_creating_it_would_break()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>
        (
            () => client.SearchPreview.PreviewAsync(SearchContractTests.Winter with { NightCount = -1 }, CancellationToken.None)
        );

        Assert.Equal((HttpStatusCode.UnprocessableEntity, SearchErrors.NightsNotPositive.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task PreviewAsync_when_a_resort_does_not_exist_throws_422_choice_unknown()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>
        (
            () => client.SearchPreview.PreviewAsync(SearchContractTests.Winter with { ResortIds = [OfflineResortId] }, CancellationToken.None)
        );

        Assert.Equal((HttpStatusCode.UnprocessableEntity, SearchStateErrors.ChoiceUnknown.Name), (failure.Status, failure.Problem?.Code));
    }
}
