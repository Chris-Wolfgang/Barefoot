using System.Net;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Hosting;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

/// <summary>
/// <see cref="ApiExitCodes"/>: each failure of the API, or of reaching it, ends a tool with the code
/// docs/MIGRATE.md gives it.
/// </summary>
public sealed class ApiExitCodesTests
{
    [Fact]
    public void Of_when_the_contract_does_not_match_is_VersionMismatch()
    {
        Assert.Equal(ExitCode.VersionMismatch, ApiExitCodes.Of(new ContractMismatchException(1, 2)));
    }



    [Fact]
    public void Of_when_the_API_could_not_be_reached_is_ApiUnavailable()
    {
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(new HttpRequestException(HttpRequestError.ConnectionError)));
    }



    [Fact]
    public void Of_when_the_client_timed_out_is_ApiUnavailable()
    {
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(new TaskCanceledException("timed out", new TimeoutException())));
    }



    [Fact]
    public void Of_when_the_caller_cancelled_is_left_to_the_tool()
    {
        Assert.Null(ApiExitCodes.Of(new TaskCanceledException()));
    }



    [Theory]
    [InlineData("database.quota_exhausted", ExitCode.QuotaExhausted)]
    [InlineData("database.missing_migration", ExitCode.MissingMigration)]
    [InlineData("database.newer_schema", ExitCode.Refused)]
    [InlineData("database.waking", ExitCode.DatabaseUnavailable)]
    [InlineData("database.unavailable", ExitCode.DatabaseUnavailable)]
    public void Of_when_the_database_is_not_ready_names_its_state(string code, ExitCode expected)
    {
        Assert.Equal(expected, ApiExitCodes.Of(Answer(HttpStatusCode.ServiceUnavailable, code)));
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway, null)]
    [InlineData(HttpStatusCode.GatewayTimeout, null)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null)]
    [InlineData(HttpStatusCode.BadGateway, "database.waking")]
    [InlineData(HttpStatusCode.GatewayTimeout, "something.else")]
    public void Of_when_a_gateway_answered_for_the_API_is_ApiUnavailable(HttpStatusCode status, string? code)
    {
        Assert.Equal(ExitCode.ApiUnavailable, ApiExitCodes.Of(Answer(status, code)));
    }



    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "something.else")]
    [InlineData(HttpStatusCode.NotFound, "database.waking")]
    [InlineData(HttpStatusCode.PreconditionFailed, "precondition.failed")]
    public void Of_when_the_API_answered_another_failure_is_left_to_the_tool(HttpStatusCode status, string? code)
    {
        Assert.Null(ApiExitCodes.Of(Answer(status, code)));
    }



    [Fact]
    public void Of_when_the_failure_is_not_the_APIs_is_left_to_the_tool()
    {
        Assert.Null(ApiExitCodes.Of(new InvalidOperationException()));
    }



    [Fact]
    public void Of_when_given_nothing_throws()
    {
        Assert.Throws<ArgumentNullException>("failure", () => ApiExitCodes.Of(null!));
    }



    private static ApiCallException Answer(HttpStatusCode status, string? code)
    {
        return new ApiCallException(status, code is null ? null : new ProblemResponse("t", (int)status, "d", code, "Error", "x"));
    }
}
