using System.Net;
using Wolfgang.Barefoot.Contracts;

namespace Wolfgang.Barefoot.ApiClient.Tests.Unit;

public sealed class RetryPolicyTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(5, 16)]
    [InlineData(6, 20)]
    [InlineData(8, 20)]
    public void DelayBefore_when_given_a_repeat_waits_a_second_doubling_up_to_twenty(int retry, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), RetryPolicy.DelayBefore(retry));
    }



    [Theory]
    [InlineData(HttpRequestError.ConnectionError, true)]
    [InlineData(HttpRequestError.NameResolutionError, true)]
    [InlineData(HttpRequestError.ResponseEnded, false)]
    [InlineData(HttpRequestError.Unknown, false)]
    public void NeverArrived_when_given_a_send_failure_is_true_only_when_no_connection_opened(HttpRequestError error, bool expected)
    {
        Assert.Equal(expected, RetryPolicy.NeverArrived(new HttpRequestException(error)));
    }



    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.waking", true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.unavailable", true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.quota_exhausted", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.missing_migration", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null, false)]
    [InlineData(HttpStatusCode.InternalServerError, "database.waking", false)]
    public void IsPassingReadiness_when_given_an_answer_is_true_only_for_a_503_that_will_pass(HttpStatusCode status, string? code, bool expected)
    {
        var problem = code is null ? null : new ProblemResponse("t", (int)status, "d", code, "Warning", "x");

        Assert.Equal(expected, RetryPolicy.IsPassingReadiness(status, problem));
    }



    [Theory]
    [InlineData(HttpStatusCode.BadGateway, null, true)]
    [InlineData(HttpStatusCode.GatewayTimeout, null, true)]
    [InlineData(HttpStatusCode.BadGateway, "database.waking", true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, null, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "", true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "database.waking", false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, "something.else", false)]
    [InlineData(HttpStatusCode.InternalServerError, null, false)]
    public void IsGatewayAnswer_when_given_an_answer_is_true_only_for_a_502_a_504_or_a_503_with_no_problem_code(HttpStatusCode status, string? code, bool expected)
    {
        var problem = code is null ? null : new ProblemResponse("t", (int)status, "d", code, "Warning", "x");

        Assert.Equal(expected, RetryPolicy.IsGatewayAnswer(status, problem));
    }
}
