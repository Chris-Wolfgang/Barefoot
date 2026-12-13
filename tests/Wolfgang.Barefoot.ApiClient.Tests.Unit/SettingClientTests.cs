using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="SettingClient"/>: each <see cref="Core.Settings.ISettingService"/> call becomes the
/// operation it is bound to, signed in, with its version as <c>If-Match</c> where it changes a value.
/// </summary>
public sealed class SettingClientTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly SettingResponse Setting = new("Scraper.PageDelay", "TimeSpan", "00:00:02", "d", "00:00:05", 4, RequiresRestart: false, UpdatedUtc: null, UpdatedBy: null);

    private static readonly string Answer = JsonSerializer.Serialize(Setting, ContractsJson.Default.SettingResponse);



    [Fact]
    public async Task ListAsync_when_called_reads_every_setting()
    {
        using var handler = Answering(HttpStatusCode.OK, "[" + Answer + "]");
        using var http = handler.Client(Root);

        var settings = await Client(http).ListAsync(CancellationToken.None);

        Assert.Equal(Setting, Assert.Single(settings));
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/settings"), "Bearer token"), Assert.Single(handler.Requests));
    }



    [Fact]
    public async Task GetAsync_when_given_a_key_reads_that_setting_at_its_escaped_route()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        var setting = await Client(http).GetAsync("a b/c", CancellationToken.None);

        Assert.Equal(Setting, setting);
        var sent = Assert.Single(handler.Requests);
        Assert.Equal(("/api/v0/settings/a%20b%2Fc", "Bearer token"), (sent.Uri.AbsolutePath, sent.Authorization));
    }



    [Fact]
    public async Task SetAsync_when_called_puts_the_value_at_the_version()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        var set = await Client(http).SetAsync("Scraper.PageDelay", 3, new SetSettingRequest("00:00:05"), CancellationToken.None);

        Assert.Equal(4, set.Version);
        Assert.Equal
        (
            new RecordedRequest(HttpMethod.Put, new Uri(Root, "api/v0/settings/Scraper.PageDelay"), "Bearer token", "\"3\"", """{"value":"00:00:05"}"""),
            Assert.Single(handler.Requests)
        );
    }



    [Fact]
    public async Task ResetAsync_when_called_deletes_the_stored_value_at_the_version()
    {
        using var handler = new RecordingHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = handler.Client(Root);

        await Client(http).ResetAsync("Scraper.PageDelay", 3, CancellationToken.None);

        Assert.Equal(new RecordedRequest(HttpMethod.Delete, new Uri(Root, "api/v0/settings/Scraper.PageDelay"), "Bearer token", "\"3\""), Assert.Single(handler.Requests));
    }



    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Calls_when_the_key_is_missing_throw_before_sending(string? key)
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);
        var client = Client(http);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.GetAsync(key!, CancellationToken.None));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.SetAsync(key!, 3, new SetSettingRequest("x"), CancellationToken.None));
        await Assert.ThrowsAnyAsync<ArgumentException>(() => client.ResetAsync(key!, 3, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    [Fact]
    public async Task SetAsync_when_the_request_is_missing_throws_before_sending()
    {
        using var handler = Answering(HttpStatusCode.OK, Answer);
        using var http = handler.Client(Root);

        await Assert.ThrowsAsync<ArgumentNullException>("request", () => Client(http).SetAsync("Scraper.PageDelay", 3, null!, CancellationToken.None));
        Assert.Empty(handler.Requests);
    }



    private static Core.Settings.ISettingService Client(HttpClient http)
    {
        return ApiClient.Create(http, new FixedTokenProvider("token"), TestClock.Create()).Settings;
    }



    private static RecordingHttpHandler Answering(HttpStatusCode status, string json)
    {
        return new RecordingHttpHandler(_ => RecordingHttpHandler.Json(status, json));
    }
}
