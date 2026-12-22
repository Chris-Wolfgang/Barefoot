using System.Net;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Wolfgang.Barefoot.Api.Platform;
using Wolfgang.Barefoot.Contracts.SystemStatus;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Platform;

/// <summary>
/// <see cref="DatabaseStatusReader"/> asks Azure Resource Manager, never the database, whether the
/// database is awake (Barefoot#130; ADR 0001 §5).
/// </summary>
public sealed class DatabaseStatusReaderTests
{
    private const string ResourceId = "/subscriptions/0000/resourceGroups/rg/providers/Microsoft.Sql/servers/sql-1/databases/barefoot";



    [Fact]
    public async Task ReadAsync_when_no_database_is_set_up_answers_not_set_without_asking()
    {
        using var handler = new RecordingHttpHandler(_ => throw new InvalidOperationException("Azure was asked."));
        var reader = Reader(handler, resourceId: " ", new RecordingLogger());

        var status = await reader.ReadAsync(CancellationToken.None);

        Assert.Equal(DatabaseStatus.NotSet, status);
        Assert.Empty(handler.Requests);
    }



    [Theory]
    [InlineData("Online", DatabaseStatus.Online)]
    [InlineData("Paused", DatabaseStatus.Paused)]
    [InlineData("Resuming", DatabaseStatus.NotSet)]
    public async Task ReadAsync_when_azure_answers_reports_the_status_it_named(string named, DatabaseStatus expected)
    {
        using var handler = Answering(HttpStatusCode.OK, $$$"""{"properties":{"status":"{{{named}}}"}}""");

        var status = await Reader(handler, ResourceId, new RecordingLogger()).ReadAsync(CancellationToken.None);

        Assert.Equal(expected, status);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri("https://management.azure.com" + ResourceId + "?api-version=2021-11-01"), "Bearer arm-token"), request);
    }



    [Fact]
    public async Task ReadAsync_when_azure_refuses_answers_not_set_and_logs_a_warning()
    {
        using var handler = Answering(HttpStatusCode.Forbidden, """{"error":{"code":"AuthorizationFailed"}}""");
        var log = new RecordingLogger();

        var status = await Reader(handler, ResourceId, log).ReadAsync(CancellationToken.None);

        Assert.Equal(DatabaseStatus.NotSet, status);
        var entry = Assert.Single(log.Entries);
        Assert.Equal((LogLevel.Warning, "The database's status could not be read from Azure Resource Manager."), (entry.Level, entry.Message));
        Assert.IsType<HttpRequestException>(entry.Exception);
    }



    [Fact]
    public async Task ReadAsync_when_the_answer_is_not_json_answers_not_set()
    {
        using var handler = Answering(HttpStatusCode.OK, "<html>");
        var log = new RecordingLogger();

        var status = await Reader(handler, ResourceId, log).ReadAsync(CancellationToken.None);

        Assert.Equal(DatabaseStatus.NotSet, status);
        Assert.IsType<JsonException>(Assert.Single(log.Entries).Exception, exactMatch: false);
    }



    [Fact]
    public async Task ReadAsync_when_no_token_can_be_had_answers_not_set_without_asking()
    {
        using var handler = Answering(HttpStatusCode.OK, """{"properties":{"status":"Online"}}""");
        var credential = DelegatedTokenCredential.Create((_, _) => throw new CredentialUnavailableException("no managed identity"));
        var log = new RecordingLogger();
        using var http = handler.Client(DatabaseStatusReader.ManagementRoot);
        var reader = new DatabaseStatusReader(http, credential, Options(ResourceId), log);

        var status = await reader.ReadAsync(CancellationToken.None);

        Assert.Equal(DatabaseStatus.NotSet, status);
        Assert.Empty(handler.Requests);
        Assert.IsType<CredentialUnavailableException>(Assert.Single(log.Entries).Exception);
    }



    [Fact]
    public async Task ReadAsync_when_azure_does_not_answer_in_time_answers_not_set()
    {
        using var handler = new RecordingHttpHandler(_ => throw new TaskCanceledException("timed out"));
        var log = new RecordingLogger();

        var status = await Reader(handler, ResourceId, log).ReadAsync(CancellationToken.None);

        Assert.Equal(DatabaseStatus.NotSet, status);
        Assert.IsType<TaskCanceledException>(Assert.Single(log.Entries).Exception);
    }



    [Fact]
    public async Task ReadAsync_when_the_caller_stops_lets_the_cancellation_through()
    {
        using var handler = Answering(HttpStatusCode.OK, """{"properties":{"status":"Online"}}""");
        var log = new RecordingLogger();
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Reader(handler, ResourceId, log).ReadAsync(stop.Token));

        Assert.Empty(log.Entries);
    }



    [Fact]
    public async Task ReadAsync_when_something_else_fails_lets_it_through()
    {
        using var handler = new RecordingHttpHandler(_ => throw new InvalidOperationException("a bug"));

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => Reader(handler, ResourceId, new RecordingLogger()).ReadAsync(CancellationToken.None));

        Assert.Equal("a bug", failure.Message);
    }



    [Fact]
    public async Task ReadAsync_when_asked_asks_for_a_resource_manager_token()
    {
        using var handler = Answering(HttpStatusCode.OK, """{"properties":{"status":"Paused"}}""");
        var scopes = new List<string>();
        var credential = DelegatedTokenCredential.Create
        (
            (context, _) =>
            {
                scopes.AddRange(context.Scopes);

                return new AccessToken("arm-token", DateTimeOffset.MaxValue);
            }
        );
        using var http = handler.Client(DatabaseStatusReader.ManagementRoot);

        await new DatabaseStatusReader(http, credential, Options(ResourceId), new RecordingLogger()).ReadAsync(CancellationToken.None);

        Assert.Equal(["https://management.azure.com/.default"], scopes);
    }



    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"properties":1}""")]
    [InlineData("""{"properties":{}}""")]
    [InlineData("""{"properties":{"status":1}}""")]
    [InlineData("""{"properties":{"status":"online"}}""")]
    public void StatusOf_when_the_answer_names_no_status_it_knows_is_not_set(string json)
    {
        using var database = JsonDocument.Parse(json);

        Assert.Equal(DatabaseStatus.NotSet, DatabaseStatusReader.StatusOf(database.RootElement));
    }



    private static RecordingHttpHandler Answering(HttpStatusCode status, string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(status, json));
    }



    private static DatabaseStatusReader Reader(RecordingHttpHandler handler, string resourceId, RecordingLogger log)
    {
        var credential = DelegatedTokenCredential.Create((_, _) => new AccessToken("arm-token", DateTimeOffset.MaxValue));

        // The client is not disposed: disposing it would dispose the handler the test still reads.
        return new DatabaseStatusReader(handler.Client(DatabaseStatusReader.ManagementRoot), credential, Options(resourceId), log);
    }



    private static IOptions<DatabaseStatusOptions> Options(string resourceId)
    {
        return Microsoft.Extensions.Options.Options.Create(new DatabaseStatusOptions { ResourceId = resourceId });
    }
}
