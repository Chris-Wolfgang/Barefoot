using System.Globalization;
using System.Net;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <c>bf settings list / get / set / reset</c> (issue #123; ADR 0011, docs/SETTINGS.md): each checks
/// the API's revision, a change names the version it read as <c>If-Match</c>, and the API's answers
/// about the key, the value and a change made meanwhile come out as one line and an exit code.
/// </summary>
public sealed class SettingsCommandTests
{
    private const string Key = "run.lease_seconds";

    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Uri One = new(Root, $"api/v0/settings/{Key}");

    private static readonly IConfiguration Configured = AdminRun.Configuration(("Api:BaseUrl", Root.AbsoluteUri));

    private static readonly DateTimeOffset Changed = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

    private static readonly SettingResponse Stored = new(Key, "Int32", "300", "How long a claim is held.", "600", 3, false, Changed, "ada@example.com");

    private static readonly SettingResponse Unstored = Stored with { Value = "300", Version = 0, UpdatedUtc = null, UpdatedBy = null };



    [Fact]
    public async Task RunAsync_when_listing_checks_the_version_and_writes_one_tab_separated_line_per_setting()
    {
        var other = Unstored with { Key = "digest.max_recipients_per_owner", Default = "5", Value = "5", Description = "How many addresses." };
        using var network = Answering(_ => RecordingHttpHandler.Json(HttpStatusCode.OK, "[" + Json(Stored) + "," + Json(other) + "]"));

        var run = await AdminRun.StartAsync(["settings", "list"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            $"run.lease_seconds\t600\t300\tada@example.com\tHow long a claim is held.{Environment.NewLine}"
            + $"digest.max_recipients_per_owner\t5\t5\t-\tHow many addresses.{Environment.NewLine}",
            run.Output
        );
        Assert.Equal
        (
            [
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), null),
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/settings"), "Bearer"),
            ],
            network.Requests
        );
    }



    [Fact]
    public async Task RunAsync_when_getting_a_setting_writes_every_field_one_to_a_line()
    {
        using var network = Answering(_ => Setting(Stored));

        var run = await AdminRun.StartAsync(["settings", "get", Key], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            string.Join
            (
                Environment.NewLine,
                "key: run.lease_seconds",
                "value: 600",
                "default: 300",
                "type: Int32",
                "description: How long a claim is held.",
                "version: 3",
                "requires-restart: false",
                "updated-by: ada@example.com",
                "updated-at: 2026-12-01T09:30:00.0000000+00:00",
                ""
            ),
            run.Output
        );
        Assert.Equal(new RecordedRequest(HttpMethod.Get, One, "Bearer"), network.Requests[^1]);
    }



    [Fact]
    public void Text_when_nothing_is_stored_writes_a_dash_for_who_and_when_and_says_a_restart_is_needed()
    {
        var text = SettingsCommand.Text(Unstored with { RequiresRestart = true });

        Assert.Contains($"requires-restart: true{Environment.NewLine}updated-by: -{Environment.NewLine}updated-at: -", text, StringComparison.Ordinal);
    }



    [Theory]
    [InlineData("get")]
    [InlineData("set", "600")]
    [InlineData("reset")]
    public async Task RunAsync_when_the_key_is_unknown_says_so_and_exits_Usage(string step, params string[] rest)
    {
        using var network = Answering(_ => Problem(HttpStatusCode.NotFound, "setting.not_found", "There is no setting called 'nope'."));

        var run = await AdminRun.StartAsync(["settings", step, "nope", .. rest], Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal("There is no setting called 'nope'." + Environment.NewLine, run.Error);
        Assert.Empty(run.Output);
        Assert.Equal(2, network.Requests.Count);
    }



    [Fact]
    public async Task RunAsync_when_setting_a_value_reads_the_version_and_puts_the_value_at_it()
    {
        var saved = Stored with { Value = "900", Version = 4 };
        using var network = Answering(request => request.Method == HttpMethod.Put ? Setting(saved) : Setting(Stored));

        var run = await AdminRun.StartAsync(["settings", "set", Key, "900"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SettingsCommand.Text(saved) + Environment.NewLine, run.Output);
        Assert.Equal
        (
            [
                new RecordedRequest(HttpMethod.Get, One, "Bearer"),
                new RecordedRequest(HttpMethod.Put, One, "Bearer", "\"3\"", """{"value":"900"}"""),
            ],
            network.Requests.Skip(1)
        );
    }



    [Fact]
    public async Task RunAsync_when_the_value_is_refused_says_why_and_exits_Usage()
    {
        using var network = Answering
        (
            request => request.Method == HttpMethod.Put
                ? Problem(HttpStatusCode.UnprocessableEntity, "setting.value_invalid", "The value of run.lease_seconds is refused. It must be at least 60.")
                : Setting(Stored)
        );

        var run = await AdminRun.StartAsync(["settings", "set", Key, "5"], Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal("The value of run.lease_seconds is refused. It must be at least 60." + Environment.NewLine, run.Error);
        Assert.Empty(run.Output);
    }



    [Theory]
    [InlineData(new[] { "set", Key, "900" }, "PUT")]
    [InlineData(new[] { "reset", Key }, "DELETE")]
    public async Task RunAsync_when_someone_else_changed_the_setting_meanwhile_shows_their_value_and_exits_Refused(string[] args, string method)
    {
        var theirs = Stored with { Value = "1200", Version = 4, UpdatedBy = "grace@example.com" };
        var reads = 0;
        using var network = Answering
        (
            request =>
            {
                if (string.Equals(request.Method.Method, method, StringComparison.Ordinal))
                {
                    return Problem(HttpStatusCode.PreconditionFailed, "precondition.failed", "It was changed since you read it.");
                }

                reads++;

                return Setting(reads == 1 ? Stored : theirs);
            }
        );

        var run = await AdminRun.StartAsync(["settings", .. args], Configured, network: network);

        Assert.Equal(ExitCode.Refused, run.ExitCode);
        Assert.Equal
        (
            "run.lease_seconds was changed by grace@example.com while bf was changing it, so nothing was changed. Its value is now 1200. Run the command again to change it." + Environment.NewLine,
            run.Error
        );
        Assert.Empty(run.Output);
        Assert.Equal(2, reads);
    }



    [Fact]
    public void ChangedMeanwhile_when_nobody_is_named_says_someone_else()
    {
        Assert.StartsWith("run.lease_seconds was changed by someone else ", SettingsCommand.ChangedMeanwhile(Unstored), StringComparison.Ordinal);
    }



    [Fact]
    public async Task RunAsync_when_resetting_a_stored_value_deletes_it_at_its_version_and_writes_the_default()
    {
        using var network = Answering(request => request.Method == HttpMethod.Delete ? new HttpResponseMessage(HttpStatusCode.NoContent) : Setting(Stored));

        var run = await AdminRun.StartAsync(["settings", "reset", Key], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SettingsCommand.Text(Unstored) + Environment.NewLine, run.Output);
        Assert.Equal(new RecordedRequest(HttpMethod.Delete, One, "Bearer", "\"3\""), network.Requests[^1]);
    }



    [Fact]
    public async Task RunAsync_when_resetting_a_setting_already_at_its_default_sends_no_delete()
    {
        using var network = Answering(_ => Setting(Unstored));

        var run = await AdminRun.StartAsync(["settings", "reset", Key], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SettingsCommand.Text(Unstored) + Environment.NewLine, run.Output);
        Assert.DoesNotContain(network.Requests, request => request.Method == HttpMethod.Delete);
    }



    [Theory]
    [InlineData("get")]
    [InlineData("set", Key)]
    [InlineData("reset")]
    public async Task RunAsync_when_an_argument_is_missing_exits_Usage_without_a_call(params string[] args)
    {
        using var network = Answering(_ => Setting(Stored));

        var run = await AdminRun.StartAsync(["settings", .. args], Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.NotEmpty(run.Error);
        Assert.Empty(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_API_is_older_says_so_and_exits_VersionMismatch_without_reading()
    {
        using var network = new RecordingHttpHandler(_ => Version(ContractVersion.Revision - 1));

        var run = await AdminRun.StartAsync(["settings", "get", Key], Configured, network: network);

        Assert.Equal(ExitCode.VersionMismatch, run.ExitCode);
        Assert.Single(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_names_the_four_steps_without_a_call()
    {
        var run = await AdminRun.StartAsync(["settings", "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.All
        (
            ["list", "get", "set", "reset"],
            step => Assert.Contains("  " + step + " ", run.Output, StringComparison.Ordinal)
        );
    }



    [Theory]
    [InlineData("settings", "Reads and changes the operating settings", "Lists every setting, one to a line")]
    [InlineData("settings get", "Shows one setting: its value", "The setting's key, such as run.lease_seconds.")]
    [InlineData("settings set", "Changes one setting's value.", "The new value, as invariant text")]
    [InlineData("settings reset", "Returns one setting to its default.", "The setting's key, such as run.lease_seconds.")]
    public async Task RunAsync_when_asked_for_help_on_a_step_says_what_it_and_its_arguments_do(string command, string says, string alsoSays)
    {
        var run = await AdminRun.StartAsync([.. command.Split(' '), "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains(says, run.Output, StringComparison.Ordinal);
        Assert.Contains(alsoSays, run.Output, StringComparison.Ordinal);
    }



    private static RecordingHttpHandler Answering(Func<HttpRequestMessage, HttpResponseMessage> settings)
    {
        return new RecordingHttpHandler
        (
            request => request.RequestUri!.AbsolutePath.EndsWith("/version", StringComparison.Ordinal)
                ? Version(ContractVersion.Revision)
                : settings(request)
        );
    }



    private static HttpResponseMessage Setting(SettingResponse setting)
    {
        return RecordingHttpHandler.Json(HttpStatusCode.OK, Json(setting));
    }



    private static string Json(SettingResponse setting)
    {
        return System.Text.Json.JsonSerializer.Serialize(setting, ContractsJson.Default.SettingResponse);
    }



    private static HttpResponseMessage Problem(HttpStatusCode status, string code, string detail)
    {
        return RecordingHttpHandler.Json
        (
            status,
            string.Create(CultureInfo.InvariantCulture, $$"""{"type":"t","status":{{(int)status}},"detail":"{{detail}}","code":"{{code}}","severity":"warning","traceId":"x"}""")
        );
    }



    private static HttpResponseMessage Version(int revision)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{revision}}}""")
        );
    }
}
