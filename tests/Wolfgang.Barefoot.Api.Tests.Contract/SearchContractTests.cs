using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Contract;

/// <summary>
/// Every search operation, through the real <see cref="Wolfgang.Barefoot.ApiClient.ApiClient"/> to the real host and a
/// database (ADR 0010 §5): what one side sends, the other reads.
/// </summary>
public sealed class SearchContractTests
{
    /// <summary>At least the longest wait of the client between two sends (ADR 0010 §7).</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(20);

    /// <summary>A search of the one resort the host has; other contract tests make it too.</summary>
    internal static readonly SearchDefinition Winter = new()
    {
        Name = "Winter",
        Brand = Brand.Sandals,
        ResortIds = [ContractHost.ResortId],
        NightCount = 7,
        AdultCount = 2,
        WindowKind = WindowKind.OneTime,
        FirstCheckIn = new DateOnly(2027, 1, 10),
        LastCheckIn = new DateOnly(2027, 1, 20),
    };



    [Fact]
    public async Task CreateAsync_when_the_definition_is_valid_stores_a_draft_that_GetAsync_reads_back()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);
        var read = await client.Searches.GetAsync(created.Id, CancellationToken.None);

        Assert.Equal(SearchStatus.Draft, created.Status);
        Assert.Equal(JsonOf(Winter), JsonOf(created.Definition));
        Assert.Equal(JsonOf(created), JsonOf(read));
    }



    [Fact]
    public async Task ListAsync_when_searches_exist_pages_them_by_name()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var summer = await client.Searches.CreateAsync(Winter with { Name = "Summer" }, ownerId: null, CancellationToken.None);
        var winter = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);

        var first = await client.Searches.ListAsync(new SearchFilter(), new PageRequest(Size: 1), CancellationToken.None);
        var second = await client.Searches.ListAsync(new SearchFilter(), new PageRequest(After: first.NextCursor, Size: 1), CancellationToken.None);

        Assert.Equal([summer.Id, winter.Id], [.. first.Items.Select(search => search.Id), .. second.Items.Select(search => search.Id)]);
        Assert.Equal((2, 2), (first.TotalCount, second.TotalCount));
    }



    [Fact]
    public async Task ListAsync_when_filtered_by_status_and_name_sends_both()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        await client.Searches.CreateAsync(Winter with { Name = "Summer" }, ownerId: null, CancellationToken.None);
        var winter = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);

        var page = await client.Searches.ListAsync(new SearchFilter(SearchStatus.Draft, "Wint"), new PageRequest(), CancellationToken.None);

        Assert.Equal(winter.Id, Assert.Single(page.Items).Id);
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_current_changes_the_definition()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);

        var updated = await client.Searches.UpdateAsync(created.Id, created.Version, Winter with { NightCount = 5 }, CancellationToken.None);

        Assert.Equal(5, updated.Definition.NightCount);
        Assert.Equal(JsonOf(updated), JsonOf(await client.Searches.GetAsync(created.Id, CancellationToken.None)));
    }



    [Fact]
    public async Task UpdateAsync_when_the_version_is_stale_throws_412_precondition_failed()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);
        await client.Searches.UpdateAsync(created.Id, created.Version, Winter with { NightCount = 5 }, CancellationToken.None);

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.UpdateAsync(created.Id, created.Version, Winter, CancellationToken.None));

        Assert.Equal((HttpStatusCode.PreconditionFailed, PreconditionErrors.Failed.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task ActivateAsync_when_the_search_is_a_draft_makes_it_active()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);

        var active = await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);

        Assert.Equal(SearchStatus.Active, active.Status);
    }



    [Fact]
    public async Task DeactivateAsync_when_the_search_is_active_stops_it()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);
        var active = await client.Searches.ActivateAsync(created.Id, created.Version, CancellationToken.None);

        var stopped = await client.Searches.DeactivateAsync(active.Id, active.Version, CancellationToken.None);

        Assert.NotEqual(SearchStatus.Active, stopped.Status);
    }



    [Fact]
    public async Task DeleteAsync_when_the_version_is_current_removes_the_search()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();
        var created = await client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None);

        await client.Searches.DeleteAsync(created.Id, created.Version, CancellationToken.None);

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.GetAsync(created.Id, CancellationToken.None));
        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }



    [Fact]
    public async Task GetAsync_when_no_search_has_the_id_throws_404()
    {
        await using var host = await ContractHost.StartAsync();
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.GetAsync(Guid.NewGuid(), CancellationToken.None));

        Assert.Equal(HttpStatusCode.NotFound, failure.Status);
    }



    [Fact]
    public async Task CreateAsync_when_nobody_is_signed_in_throws_401_not_signed_in()
    {
        await using var host = await ContractHost.StartAsync(signedIn: false);
        var client = host.Client();

        var failure = await Assert.ThrowsAsync<ApiCallException>(() => client.Searches.CreateAsync(Winter, ownerId: null, CancellationToken.None));

        Assert.Equal((HttpStatusCode.Unauthorized, GeneralErrors.NotSignedIn.Name), (failure.Status, failure.Problem?.Code));
    }



    [Fact]
    public async Task GetAsync_when_the_database_never_becomes_ready_throws_503_after_the_retries()
    {
        await using var host = await ContractHost.StartAsync(ready: false);
        var client = host.Client();

        var call = client.Searches.GetAsync(Guid.NewGuid(), CancellationToken.None);

        while (!call.IsCompleted)
        {
            host.Clock.Advance(LongestWait);
            await Task.Yield();
        }

        ApiCallException? failure = null;

        try
        {
            await call;
        }
        catch (ApiCallException caught)
        {
            failure = caught;
        }

        Assert.Equal(HttpStatusCode.ServiceUnavailable, failure?.Status);
    }



    /// <summary>
    /// The JSON the API writes for a search: the records hold lists, which compare by reference.
    /// </summary>
    private static string JsonOf(SearchResponse search)
    {
        return JsonSerializer.Serialize(search, ContractsJson.Default.SearchResponse);
    }



    private static string JsonOf(SearchDefinition definition)
    {
        return JsonSerializer.Serialize(definition, ContractsJson.Default.SearchDefinition);
    }
}
