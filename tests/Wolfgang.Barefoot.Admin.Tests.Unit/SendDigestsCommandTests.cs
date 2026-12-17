using System.Globalization;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <c>bf send-digests</c> (issue #106; ADR 0006, ADR 0007): it checks the API's revision, asks the API
/// to send the run's pending digests once, writes the counts, and exits with the code they give.
/// </summary>
public sealed class SendDigestsCommandTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Run = Guid.Parse("e0000000-0000-4000-8000-00000000000e");

    private static readonly IConfiguration Configured = AdminRun.Configuration(("Api:BaseUrl", Root.AbsoluteUri));



    [Fact]
    public async Task RunAsync_when_every_digest_is_sent_checks_the_version_sends_once_and_exits_Ok()
    {
        using var network = Answering(3, 0);

        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal($"sent: 3{Environment.NewLine}failed: 0{Environment.NewLine}", run.Output);
        Assert.Equal
        (
            [
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), null),
                new RecordedRequest(HttpMethod.Post, new Uri(Root, $"api/v0/runs/{Run}/digests/send"), "Bearer"),
            ],
            network.Requests
        );
    }



    [Fact]
    public async Task RunAsync_when_run_again_and_nothing_is_pending_sends_nothing_and_exits_Ok()
    {
        using var network = Answering(0, 0);

        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal($"sent: 0{Environment.NewLine}failed: 0{Environment.NewLine}", run.Output);
    }



    [Theory]
    [InlineData(3, 1, ExitCode.Partial)]
    [InlineData(0, 2, ExitCode.Failed)]
    public async Task RunAsync_when_some_digests_fail_writes_the_counts_and_exits_with_their_code(int sent, int failed, ExitCode expected)
    {
        using var network = Answering(sent, failed);

        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(expected, run.ExitCode);
        Assert.Equal(SendDigestsCommand.Text(new DigestSendResponse(sent, failed)) + Environment.NewLine, run.Output);
    }



    [Theory]
    [InlineData(0, 0, ExitCode.Ok)]
    [InlineData(1, 0, ExitCode.Ok)]
    [InlineData(1, 1, ExitCode.Partial)]
    [InlineData(0, 1, ExitCode.Failed)]
    public void ExitCodeOf_when_given_the_counts_gives_Ok_with_no_failure_Partial_with_some_and_Failed_with_only_failures(int sent, int failed, ExitCode expected)
    {
        Assert.Equal(expected, SendDigestsCommand.ExitCodeOf(new DigestSendResponse(sent, failed)));
    }



    [Theory]
    [InlineData("send-digests")]
    [InlineData("send-digests", "--run", "not-a-run")]
    public async Task RunAsync_when_the_run_is_missing_or_not_an_id_exits_Usage_without_a_call(params string[] args)
    {
        using var network = Answering(1, 0);

        var run = await AdminRun.StartAsync(args, Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.NotEmpty(run.Error);
        Assert.Empty(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_API_is_older_says_so_and_exits_VersionMismatch_without_sending()
    {
        using var network = new RecordingHttpHandler(_ => Version(ContractVersion.Revision - 1));

        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.VersionMismatch, run.ExitCode);
        Assert.Equal("The API is older than this tool. Deploy the API." + Environment.NewLine, run.Error);
        Assert.Single(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_address_is_not_set_exits_Usage()
    {
        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], AdminRun.Configuration());

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal(ApiConnection.NotSet + Environment.NewLine, run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_caller_may_not_send_logs_the_answer_and_exits_Failed()
    {
        using var network = new RecordingHttpHandler
        (
            request => request.Method == HttpMethod.Get
                ? Version(ContractVersion.Revision)
                : new HttpResponseMessage(HttpStatusCode.Forbidden)
        );

        var run = await AdminRun.StartAsync(["send-digests", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal("bf failed: The API answered 403.", Assert.Single(run.Logged, line => line.Level == LogLevel.Error).Message);
    }



    [Fact]
    public async Task RunAsync_when_asked_for_help_says_what_the_verb_and_its_option_do_without_a_call()
    {
        var run = await AdminRun.StartAsync(["send-digests", "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains("Mails every digest of a run that is still waiting to be sent.", run.Output, StringComparison.Ordinal);
        Assert.Contains("The run whose digests are sent.", run.Output, StringComparison.Ordinal);
    }



    [Fact]
    public void Connect_when_given_the_address_makes_a_client_on_it()
    {
        using var http = Program.Connect(Root);

        Assert.Equal(Root, http.BaseAddress);
    }



    private static RecordingHttpHandler Answering(int sent, int failed)
    {
        return new RecordingHttpHandler
        (
            request => request.Method == HttpMethod.Get
                ? Version(ContractVersion.Revision)
                : RecordingHttpHandler.Json
                (
                    HttpStatusCode.OK,
                    string.Create(CultureInfo.InvariantCulture, $$"""{"sentCount":{{sent}},"failedCount":{{failed}}}""")
                )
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
