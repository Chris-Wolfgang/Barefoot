using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Contracts.Digests;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Admin.Tests.Unit;

/// <summary>
/// <c>bf digests status</c> (ADR 0006 §5, ADR 0007): it checks the API's revision, reads every page of
/// the list of every owner's digests, narrowed to one run when asked, and writes one tab-separated
/// line per delivery.
/// </summary>
public sealed class DigestsCommandTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private static readonly Guid Run = Guid.Parse("e0000000-0000-4000-8000-00000000000e");

    private static readonly Guid Search = Guid.Parse("50000000-0000-4000-8000-000000000005");

    private static readonly IConfiguration Configured = AdminRun.Configuration(("Api:BaseUrl", Root.AbsoluteUri));

    private static readonly DateTimeOffset Stored = new(2026, 12, 1, 6, 0, 0, TimeSpan.Zero);

    private static readonly DigestDeliveryResponse Sent = new
    (
        Guid.Parse("d0000000-0000-4000-8000-000000000001"),
        Search,
        Run,
        "ada@example.com",
        "Your digest",
        DeliveryStatus.Sent,
        1,
        Stored,
        Stored.AddMinutes(5)
    );

    private static readonly DigestDeliveryResponse Pending = Sent with
    {
        Id = Guid.Parse("d0000000-0000-4000-8000-000000000002"),
        RecipientAddress = "bob@example.com",
        Status = DeliveryStatus.Pending,
        AttemptCount = 0,
        SentUtc = null,
    };



    [Fact]
    public async Task RunAsync_when_listing_every_run_checks_the_version_reads_every_page_and_writes_a_line_per_delivery()
    {
        using var network = Answering
        (
            request => request.RequestUri!.Query.Contains("after=next", StringComparison.Ordinal)
                ? PageOf(null, Pending)
                : PageOf("next", Sent)
        );

        var run = await AdminRun.StartAsync(["digests", "status"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            $"{Sent.Id}\t{Run}\t{Search}\tSent\t1\t2026-12-01T06:00:00.0000000+00:00\t2026-12-01T06:05:00.0000000+00:00\tada@example.com{Environment.NewLine}"
            + $"{Pending.Id}\t{Run}\t{Search}\tPending\t0\t2026-12-01T06:00:00.0000000+00:00\t-\tbob@example.com{Environment.NewLine}",
            run.Output
        );
        Assert.Equal
        (
            [
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), null),
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/digests?size=200"), "Bearer"),
                new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/digests?after=next&size=200"), "Bearer"),
            ],
            network.Requests
        );
    }



    [Fact]
    public async Task RunAsync_when_given_a_run_asks_only_for_its_digests()
    {
        using var network = Answering(_ => PageOf(null, Sent));

        var run = await AdminRun.StartAsync(["digests", "status", "--run", Run.ToString()], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal(DigestsCommand.Line(Sent) + Environment.NewLine, run.Output);
        Assert.Equal(new Uri(Root, $"api/v0/digests?runId={Run}&size=200"), network.Requests[^1].Uri);
    }



    [Fact]
    public async Task RunAsync_when_some_digests_are_not_sent_lists_them_and_exits_Ok()
    {
        var failed = Pending with { Status = DeliveryStatus.Failed, AttemptCount = 2 };
        using var network = Answering(_ => PageOf(null, Pending, failed));

        var run = await AdminRun.StartAsync(["digests", "status"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Equal
        (
            DigestsCommand.Line(Pending) + Environment.NewLine + DigestsCommand.Line(failed) + Environment.NewLine,
            run.Output
        );
    }



    [Fact]
    public async Task RunAsync_when_there_are_no_digests_writes_nothing_and_exits_Ok()
    {
        using var network = Answering(_ => PageOf(null));

        var run = await AdminRun.StartAsync(["digests", "status"], Configured, network: network);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Empty(run.Output);
    }



    [Fact]
    public async Task RunAsync_when_the_run_is_not_an_id_exits_Usage_without_a_call()
    {
        using var network = Answering(_ => PageOf(null));

        var run = await AdminRun.StartAsync(["digests", "status", "--run", "not-a-run"], Configured, network: network);

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.NotEmpty(run.Error);
        Assert.Empty(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_API_is_newer_says_so_and_exits_VersionMismatch_without_listing()
    {
        using var network = new RecordingHttpHandler(_ => Version(ContractVersion.Revision + 1));

        var run = await AdminRun.StartAsync(["digests", "status"], Configured, network: network);

        Assert.Equal(ExitCode.VersionMismatch, run.ExitCode);
        Assert.Single(network.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_address_is_not_set_exits_Usage()
    {
        var run = await AdminRun.StartAsync(["digests", "status"], AdminRun.Configuration());

        Assert.Equal(ExitCode.Usage, run.ExitCode);
        Assert.Equal(ApiConnection.NotSet + Environment.NewLine, run.Error);
    }



    [Fact]
    public async Task RunAsync_when_the_caller_may_not_list_logs_the_answer_and_exits_Failed()
    {
        using var network = Answering(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var run = await AdminRun.StartAsync(["digests", "status"], Configured, network: network);

        Assert.Equal(ExitCode.Failed, run.ExitCode);
        Assert.Equal("bf failed: The API answered 403.", Assert.Single(run.Logged, line => line.Level == LogLevel.Error).Message);
    }



    [Theory]
    [InlineData("digests", "Reads the digests the API has stored and sent.", "status")]
    [InlineData("digests status", "Lists every digest delivery, one to a line", "Only the digests of this run.")]
    public async Task RunAsync_when_asked_for_help_says_what_the_verb_and_its_option_do(string command, string says, string alsoSays)
    {
        var run = await AdminRun.StartAsync([.. command.Split(' '), "--help"], Configured);

        Assert.Equal(ExitCode.Ok, run.ExitCode);
        Assert.Contains(says, run.Output, StringComparison.Ordinal);
        Assert.Contains(alsoSays, run.Output, StringComparison.Ordinal);
    }



    private static RecordingHttpHandler Answering(Func<HttpRequestMessage, HttpResponseMessage> digests)
    {
        return new RecordingHttpHandler
        (
            request => request.RequestUri!.AbsolutePath.EndsWith("/version", StringComparison.Ordinal)
                ? Version(ContractVersion.Revision)
                : digests(request)
        );
    }



    private static HttpResponseMessage PageOf(string? next, params DigestDeliveryResponse[] items)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            JsonSerializer.Serialize(new Page<DigestDeliveryResponse>(items, next, null, 0, items.Length), ContractsJson.Default.PageDigestDeliveryResponse)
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
