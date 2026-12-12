using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ReadinessClient"/>: <c>getReadiness</c> anonymously, <c>getSystemSchema</c> signed in.
/// </summary>
public sealed class ReadinessClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task GetAsync_when_called_reads_the_state_without_signing_in()
    {
        var readiness = new ReadinessResponse(ReadinessStatus.MissingMigration, "database.missing_migration", "Missing migration: 002_b.", 1, 0.5, ResetsAtUtc: null, ["002_b"]);
        using var handler = Answering(JsonSerializer.Serialize(readiness, ContractsJson.Default.ReadinessResponse));
        using var http = handler.Client(Root);

        var read = await Client(http).GetAsync(CancellationToken.None);

        Assert.Equal((ReadinessStatus.MissingMigration, "002_b"), (read.State, Assert.Single(read.PendingMigrations)));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/readiness"), Authorization: null), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetSchemaAsync_when_called_reads_the_schema_signed_in()
    {
        using var handler = Answering("""{"current":"001_a","expected":"001_a","upToDate":true}""");
        using var http = handler.Client(Root);

        Assert.Equal(new SchemaResponse("001_a", "001_a", UpToDate: true), await Client(http).GetSchemaAsync(CancellationToken.None));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/system/schema"), "Bearer token"), Assert.Single(handler.Requests));
    }



    private static ReadinessClient Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Readiness;
    }



    private static RecordingHttpHandler Answering(string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, json));
    }
}
