using System.Net;
using System.Net.Http.Headers;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiCallException.RetryAt"/>: a failed answer keeps the instant its <c>Retry-After</c>
/// header names, so a tool can say when a used-up allowance comes back (ADR 0001 §3, issue #125).
/// </summary>
public sealed class ApiCallExceptionRetryAtTests
{
    private static readonly Uri Root = new("https://api.example.com/");

    private const string QuotaProblem = """{"type":"https://barefoot.example/errors/database.quota_exhausted","status":503,"detail":"d","code":"database.quota_exhausted","severity":"Error","traceId":"00-abc-01"}""";



    [Fact]
    public async Task GetAsync_when_the_answer_names_a_date_to_retry_at_keeps_it()
    {
        var resetsAt = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        using var handler = new RecordingHttpHandler
        (
            _ =>
            {
                var answer = RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, QuotaProblem);
                answer.Headers.RetryAfter = new RetryConditionHeaderValue(resetsAt);
                return answer;
            }
        );

        var failed = await GetVersionAsync(handler);

        Assert.Equal(resetsAt, failed.RetryAt);
    }



    [Fact]
    public async Task GetAsync_when_the_answer_names_no_retry_has_no_instant()
    {
        using var handler = new RecordingHttpHandler(_ => RecordingHttpHandler.Json(HttpStatusCode.ServiceUnavailable, QuotaProblem));

        var failed = await GetVersionAsync(handler);

        Assert.Null(failed.RetryAt);
    }



    [Fact]
    public void Constructor_when_given_no_instant_has_none()
    {
        var failed = new ApiCallException(HttpStatusCode.Forbidden, problem: null);

        Assert.Null(failed.RetryAt);
        Assert.Equal(HttpStatusCode.Forbidden, failed.Status);
    }



    private static async Task<ApiCallException> GetVersionAsync(RecordingHttpHandler handler)
    {
        using var http = handler.Client(Root);
        var transport = new ApiTransport(http, new FixedTokenProvider("token"), TestClock.Create());

        return await Assert.ThrowsAsync<ApiCallException>
        (
            () => transport.GetAsync("version", ContractsJson.Default.VersionResponse, signedIn: false, CancellationToken.None)
        );
    }
}
