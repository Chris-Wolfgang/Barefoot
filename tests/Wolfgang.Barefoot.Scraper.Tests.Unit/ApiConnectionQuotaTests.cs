using System.CommandLine;
using System.Globalization;
using System.Net;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Hosting;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Scraper.Tests.Unit;

/// <summary>
/// <see cref="ApiConnection"/>: a used-up free allowance is the sentence of ADR 0001 §3 and exit code
/// 9, the same as <c>bf-maint</c> (issue #125).
/// </summary>
public sealed class ApiConnectionQuotaTests
{
    private static readonly Uri Root = new("https://api.example.com/");



    [Fact]
    public async Task RunAsync_when_the_answer_names_the_reset_prints_it_in_UTC_and_local_time_and_exits_QuotaExhausted()
    {
        var clock = TestClock.Create();
        clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(-5), "test", "test"));
        var resetsAt = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        using var handler = new RecordingHttpHandler(_ => Version());
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        var exitCode = await new ApiConnection(Root, handler.Client, clock).RunAsync
        (
            new InvocationConfiguration { Output = output, Error = error },
            (_, _) => throw new ApiCallException(HttpStatusCode.ServiceUnavailable, Problem("database.quota_exhausted"), resetsAt),
            CancellationToken.None
        );

        Assert.Equal((int)ExitCode.QuotaExhausted, exitCode);
        Assert.Equal
        (
            "Monthly free database allowance used up. The database is paused until 1 December 2026 00:00 UTC (7:00 PM 30 November, local time)." + Environment.NewLine,
            error.ToString()
        );
    }



    [Fact]
    public async Task RunAsync_when_another_readiness_failure_names_a_retry_writes_the_answer_unchanged()
    {
        using var handler = new RecordingHttpHandler(_ => Version());
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        using var output = new StringWriter(CultureInfo.InvariantCulture);

        var exitCode = await new ApiConnection(Root, handler.Client, TestClock.Create()).RunAsync
        (
            new InvocationConfiguration { Output = output, Error = error },
            (_, _) => throw new ApiCallException(HttpStatusCode.ServiceUnavailable, Problem("database.unavailable"), TestClock.DefaultStart),
            CancellationToken.None
        );

        Assert.Equal((int)ExitCode.DatabaseUnavailable, exitCode);
        Assert.Equal("The API answered 503 (database.unavailable): d" + Environment.NewLine, error.ToString());
    }



    private static HttpResponseMessage Version()
    {
        return RecordingHttpHandler.Json
        (
            HttpStatusCode.OK,
            string.Create(CultureInfo.InvariantCulture, $$"""{"buildVersion":"1.0.0","contractVersion":"v0","revision":{{ContractVersion.Revision}}}""")
        );
    }



    private static ProblemResponse Problem(string code)
    {
        return new ProblemResponse("t", 503, "d", code, "Error", "x");
    }
}
