using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Catalog;
using Wolfgang.Barefoot.Contracts.Searches;
using Wolfgang.Barefoot.Core.Catalog;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ReferenceDataClient"/>: each <see cref="IReferenceDataService"/> call becomes the
/// operation it is bound to, signed in, with its version as <c>If-Match</c> where it names one.
/// </summary>
public sealed class ReferenceDataClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Id = Guid.Parse("60000000-0000-4000-8000-000000000006");

    private static readonly ResortResponse Resort = new
    (
        Id,
        "RES1",
        "Example Bay Resort",
        "Example Bay",
        Brand.Sandals,
        "Example Island",
        "KIN",
        DriveMinutes: 90,
        OfflineSince: null,
        TestClock.DefaultStart,
        SearchCount: 2,
        Version: 4
    );



    [Fact]
    public async Task GetStatusAsync_when_called_reads_the_catalog_status()
    {
        using var handler = Answering(JsonSerializer.Serialize(new CatalogStatusResponse(TestClock.DefaultStart), ContractsJson.Default.CatalogStatusResponse));
        using var http = handler.Client(Root);

        var status = await Client(http).GetStatusAsync(CancellationToken.None);

        Assert.Equal(TestClock.DefaultStart, status.LastRefreshedUtc);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/catalog/status"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task ListResortsAsync_when_given_text_and_a_page_sends_both()
    {
        using var handler = Answering(JsonSerializer.Serialize(new Page<ResortResponse>([Resort], null, null, 0, 1), ContractsJson.Default.PageResortResponse));
        using var http = handler.Client(Root);

        var page = await Client(http).ListResortsAsync("bay", new PageRequest(Size: 5), CancellationToken.None);

        Assert.Equal(Resort, Assert.Single(page.Items));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/resorts?find=bay&size=5"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task UpdateResortAsync_when_called_puts_the_request_at_the_version()
    {
        using var handler = Answering(JsonSerializer.Serialize(Resort, ContractsJson.Default.ResortResponse));
        using var http = handler.Client(Root);
        var request = new UpdateResortRequest("Example Bay", 90);

        var updated = await Client(http).UpdateResortAsync(Id, 4, request, CancellationToken.None);

        Assert.Equal(Resort, updated);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Put, new Uri(Root, $"api/v0/resorts/{Id}"), "Bearer token", "\"4\"", JsonSerializer.Serialize(request, ContractsJson.Default.UpdateResortRequest)),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListAirportsAsync_when_given_text_and_a_page_sends_both()
    {
        var airport = new AirportResponse(Id, "KIN", "Norman Manley", "America/Jamaica", IsDeparture: false, IsGateway: true, TestClock.DefaultStart, SearchCount: null, Version: 1);
        using var handler = Answering(JsonSerializer.Serialize(new Page<AirportResponse>([airport], null, null, 0, 1), ContractsJson.Default.PageAirportResponse));
        using var http = handler.Client(Root);

        var page = await Client(http).ListAirportsAsync("kin", new PageRequest(Size: 20), CancellationToken.None);

        Assert.Equal(airport, Assert.Single(page.Items));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/airports?find=kin&size=20"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task SetAirportTimeZoneAsync_when_called_puts_the_zone_at_the_version()
    {
        var airport = new AirportResponse(Id, "KIN", "Norman Manley", "America/Jamaica", IsDeparture: false, IsGateway: true, TestClock.DefaultStart, SearchCount: null, Version: 3);
        using var handler = Answering(JsonSerializer.Serialize(airport, ContractsJson.Default.AirportResponse));
        using var http = handler.Client(Root);
        var request = new SetAirportTimeZoneRequest("America/Jamaica");

        var updated = await Client(http).SetAirportTimeZoneAsync(Id, 2, request, CancellationToken.None);

        Assert.Equal(airport, updated);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Put, new Uri(Root, $"api/v0/airports/{Id}/time-zone"), "Bearer token", "\"2\"", JsonSerializer.Serialize(request, ContractsJson.Default.SetAirportTimeZoneRequest)),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ListVocabularyAsync_when_called_fails_until_the_API_serves_a_page()
    {
        using var handler = Answering("[]");
        using var http = handler.Client(Root);

        var failure = await Assert.ThrowsAsync<NotSupportedException>(() => Client(http).ListVocabularyAsync(kind: null, find: null, new PageRequest(), CancellationToken.None));

        Assert.Contains("listVocabulary", failure.Message, StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }



    [Fact]
    public async Task ListResortsAsync_when_given_nothing_throws_as_its_siblings_do()
    {
        using var handler = Answering("{}");
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAsync<ArgumentNullException>("page", () => client.ListResortsAsync(null, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("page", () => client.ListAirportsAsync(null, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.UpdateResortAsync(Id, 1, null!, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentNullException>("request", () => client.SetAirportTimeZoneAsync(Id, 1, null!, CancellationToken.None));
    }



    private static IReferenceDataService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).ReferenceData;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
