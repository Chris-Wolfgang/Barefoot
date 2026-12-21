using System.Net;
using System.Text.Json;
using Wolfgang.Barefoot.ApiClient;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Web.Access;
using Wolfgang.Barefoot.Web.Components.TermsOfUse;

namespace Wolfgang.Barefoot.Web.Tests.Unit.Components.TermsOfUse;

/// <summary><see cref="CallFailure"/>: which failures are shown in place, and in what words.</summary>
public sealed class CallFailureTests
{
    /// <summary>Every failure a call can end with, and whether trying again can mend it.</summary>
    public static readonly TheoryData<Exception, bool> Failures = new()
    {
        { new ApiCallException(HttpStatusCode.InternalServerError, null), true },
        { new ApiCallException(HttpStatusCode.Forbidden, null), true },
        { new ApiCallException(HttpStatusCode.Unauthorized, null), false },
        { new HttpRequestException("No route."), true },
        { new JsonException("Not JSON."), true },
        { new TaskCanceledException("Timed out."), true },
        { new SessionOverException(), false },
        { new InvalidOperationException("A defect."), false },
    };



    [Theory]
    [MemberData(nameof(Failures), DisableDiscoveryEnumeration = true)]
    public void IsOfTheCall_when_asked_says_whether_trying_again_can_mend_it(Exception failure, bool expected)
    {
        Assert.Equal(expected, CallFailure.IsOfTheCall(failure, CancellationToken.None));
    }



    [Fact]
    public void IsOfTheCall_when_the_call_was_stopped_is_false()
    {
        Assert.False(CallFailure.IsOfTheCall(new OperationCanceledException(), new CancellationToken(canceled: true)));
    }



    [Fact]
    public void IsReadiness_when_asked_is_true_only_for_a_database_that_is_not_ready()
    {
        Assert.True(CallFailure.IsReadiness(new ApiCallException(HttpStatusCode.ServiceUnavailable, Problem(DatabaseErrors.Waking.Name))));
        Assert.False(CallFailure.IsReadiness(new ApiCallException(HttpStatusCode.ServiceUnavailable, Problem("other"))));
        Assert.False(CallFailure.IsReadiness(new HttpRequestException("No route.")));
    }



    [Fact]
    public void DetailOf_when_the_api_said_why_is_its_own_words_with_the_trace_id()
    {
        var failure = new ApiCallException(HttpStatusCode.Forbidden, Problem("auth.forbidden"));

        Assert.Equal(("The API's own words.", "trace-1"), (CallFailure.DetailOf(failure), CallFailure.TraceIdOf(failure)));
    }



    [Fact]
    public void DetailOf_when_nothing_came_from_the_api_says_so_and_gives_no_trace_id()
    {
        Assert.All
        (
            new Exception[] { new HttpRequestException("api.example.com refused."), new ApiCallException(HttpStatusCode.BadGateway, null) },
            failure => Assert.Equal((CallFailure.NoAnswer, null), (CallFailure.DetailOf(failure), CallFailure.TraceIdOf(failure)))
        );
        Assert.Equal("The site could not reach its own service. Try again in a moment.", CallFailure.NoAnswer);
    }



    private static ProblemResponse Problem(string code)
    {
        return new ProblemResponse("https://example.com/errors", 503, "The API's own words.", code, "error", "trace-1");
    }
}
