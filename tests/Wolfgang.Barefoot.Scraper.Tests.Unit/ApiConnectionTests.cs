using System.CommandLine;
using System.Globalization;
using System.Net;
using System.Runtime.CompilerServices;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="ApiConnection"/>: every verb that calls the API checks its contract revision first and
/// turns a failure of the API into the exit code of ADR 0007 (issue #136).
/// </summary>
public sealed class ApiConnectionTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task RunAsync_when_the_revisions_match_runs_the_verb_after_the_check_and_gives_its_exit_code()
    {
        using var handler = new RecordingHttpHandler(_ => Version(ContractVersion.Revision));
        using var streams = new Streams();
        var verbRan = new StrongBox<bool>(false);

        var exitCode = await Connection(handler).RunAsync
        (
            streams.Invocation,
            (_, _) =>
            {
                verbRan.Value = true;
                return Task.FromResult((int)ExitCode.Partial);
            },
            CancellationToken.None
        );

        Assert.Equal((int)ExitCode.Partial, exitCode);
        Assert.True(verbRan.Value);
        Assert.Equal(new RecordedRequest(HttpMethod.Get, new Uri(Root, "api/v0/version"), null), Assert.Single(handler.Requests));
        Assert.Empty(streams.Error.ToString());
    }



    [Theory]
    [InlineData(-1, "This tool is older than the API. Update it.")]
    [InlineData(1, "The API is older than this tool. Deploy the API.")]
    public async Task RunAsync_when_the_revisions_differ_says_which_side_to_update_and_exits_VersionMismatch(int offset, string expected)
    {
        using var handler = new RecordingHttpHandler(_ => Version(ContractVersion.Revision - offset));
        using var streams = new Streams();

        var exitCode = await Connection(handler).RunAsync(streams.Invocation, NeverRun, CancellationToken.None);

        Assert.Equal((int)ExitCode.VersionMismatch, exitCode);
        Assert.Equal(expected + Environment.NewLine, streams.Error.ToString());
    }



    [Fact]
    public async Task RunAsync_when_the_address_is_not_set_says_so_and_exits_Usage_without_a_call()
    {
        using var handler = new RecordingHttpHandler(_ => Version(ContractVersion.Revision));
        using var streams = new Streams();

        var exitCode = await new ApiConnection(null, handler.Client, TestClock.Create()).RunAsync(streams.Invocation, NeverRun, CancellationToken.None);

        Assert.Equal((int)ExitCode.Usage, exitCode);
        Assert.Equal(ApiConnection.NotSet + Environment.NewLine, streams.Error.ToString());
        Assert.StartsWith("Api:BaseUrl is not set.", streams.Error.ToString(), StringComparison.Ordinal);
        Assert.Empty(handler.Requests);
    }



    [Fact]
    public async Task RunAsync_when_the_verb_meets_an_exhausted_allowance_writes_the_answer_and_exits_QuotaExhausted()
    {
        using var handler = new RecordingHttpHandler(_ => Version(ContractVersion.Revision));
        using var streams = new Streams();

        var exitCode = await Connection(handler).RunAsync
        (
            streams.Invocation,
            (_, _) => throw new ApiCallException(HttpStatusCode.ServiceUnavailable, Problem("database.quota_exhausted")),
            CancellationToken.None
        );

        Assert.Equal((int)ExitCode.QuotaExhausted, exitCode);
        Assert.Equal
        (
            "Monthly free database allowance used up. The database is paused until 1 February 2026 00:00 UTC (12:00 AM 1 February, local time)." + Environment.NewLine,
            streams.Error.ToString()
        );
    }



    [Fact]
    public async Task RunAsync_when_the_failure_has_no_exit_code_of_its_own_leaves_it_to_the_host()
    {
        using var handler = new RecordingHttpHandler(_ => Version(ContractVersion.Revision));
        using var streams = new Streams();

        await Assert.ThrowsAsync<ApiCallException>
        (
            () => Connection(handler).RunAsync
            (
                streams.Invocation,
                (_, _) => throw new ApiCallException(HttpStatusCode.Forbidden, problem: null),
                CancellationToken.None
            )
        );
    }



    private static ApiConnection Connection(RecordingHttpHandler handler)
    {
        return new ApiConnection(Root, handler.Client, TestClock.Create());
    }



    [Fact]
    public async Task NeverRun_when_a_verb_runs_fails_saying_so()
    {
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => NeverRun(null!, CancellationToken.None));

        Assert.Equal("The verb ran.", thrown.Message);
    }



    private static Task<int> NeverRun(ApiClient.ApiClient api, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("The verb ran.");
    }



    private static HttpResponseMessage Version(int revision)
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{revision}}}""")
        );
    }



    private static ProblemResponse Problem(string code)
    {
        return new ProblemResponse("t", 503, "d", code, "Warning", "x");
    }



    /// <summary>The two streams a verb is handed.</summary>
    private sealed class Streams : IDisposable
    {
        public StringWriter Output { get; } = new(CultureInfo.InvariantCulture);



        public StringWriter Error { get; } = new(CultureInfo.InvariantCulture);



        public InvocationConfiguration Invocation => new() { Output = Output, Error = Error };



        public void Dispose()
        {
            Output.Dispose();
            Error.Dispose();
        }
    }
}
