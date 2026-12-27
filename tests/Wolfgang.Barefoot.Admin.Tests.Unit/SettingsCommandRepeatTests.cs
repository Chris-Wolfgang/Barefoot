using System.Globalization;
using System.Net;
using Microsoft.Extensions.Configuration;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Settings;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <c>bf settings set / reset</c> after a 412 whose setting already is what the step asked for
/// (issue #915): the transport sends a change again after a lost answer, and a repeat of an applied
/// change is 412 (docs/API-CONVENTIONS.md), so the change landed and the step exits Ok.
/// </summary>
public sealed class SettingsCommandRepeatTests
{
    private const string Key = "run.lease_seconds";

    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly IConfiguration Configured = AdminRun.Configuration(("Api:BaseUrl", Root.AbsoluteUri));

    private static readonly DateTimeOffset Changed = new(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);

    private static readonly SettingResponse Stored = new(Key, "Int32", "300", "How long a claim is held.", "600", 3, false, Changed, "ada@example.com");



    [Fact]
    public async Task RunAsync_when_a_set_gets_412_and_the_setting_holds_the_value_asked_for_writes_it_and_exits_Ok()
    {
        var landed = Stored with { Value = "900", Version = 4 };
        var reads = 0;
        using var network = Answering
        (
            request =>
            {
                if (request.Method == HttpMethod.Put)
                {
                    return Problem();
                }

                reads++;

                return Setting(reads == 1 ? Stored : landed);
            }
        );

        var run = await AdminRun.StartAsync(["settings", "set", Key, "900"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SettingsCommand.Text(landed) + Environment.NewLine, run.Output);
        Assert.Empty(run.Error);
    }



    [Fact]
    public async Task RunAsync_when_a_reset_gets_412_and_the_setting_is_back_at_its_default_writes_it_and_exits_Ok()
    {
        var landed = Stored with { Value = "300", Version = 0, UpdatedUtc = null, UpdatedBy = null };
        var reads = 0;
        using var network = Answering
        (
            request =>
            {
                if (request.Method == HttpMethod.Delete)
                {
                    return Problem();
                }

                reads++;

                return Setting(reads == 1 ? Stored : landed);
            }
        );

        var run = await AdminRun.StartAsync(["settings", "reset", Key], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(SettingsCommand.Text(landed) + Environment.NewLine, run.Output);
        Assert.Empty(run.Error);
    }



    private static RecordingHttpHandler Answering(Func<HttpRequestMessage, HttpResponseMessage> settings)
    {
        return new RecordingHttpHandler
        (
            request => request.RequestUri!.AbsolutePath.EndsWith("/version", StringComparison.Ordinal)
                ? RecordingHttpHandler.Json
                (
                    HttpStatusCode.OK,
                    string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{ContractVersion.Revision}}}""")
                )
                : settings(request)
        );
    }



    private static HttpResponseMessage Setting(SettingResponse setting)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            System.Text.Json.JsonSerializer.Serialize(setting, ContractsJson.Default.SettingResponse)
        );
    }



    private static HttpResponseMessage Problem()
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.PreconditionFailed,
            """{"type":"t","status":412,"detail":"It was changed since you read it.","code":"precondition.failed","severity":"warning","traceId":"x"}"""
        );
    }
}
