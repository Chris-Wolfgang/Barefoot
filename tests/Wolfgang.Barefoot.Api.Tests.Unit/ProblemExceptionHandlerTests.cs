using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class ProblemExceptionHandlerTests
{
    [Fact]
    public void ProblemOf_when_a_service_refused_returns_the_problem_of_its_code()
    {
        var problem = ProblemExceptionHandler.ProblemOf(new ErrorCodeException(PreconditionErrors.Failed), "trace-1");

        Assert.Equal(Problems.Of(PreconditionErrors.Failed, "trace-1"), problem);
    }



    [Fact]
    public void ProblemOf_when_the_host_could_not_read_the_request_returns_malformed()
    {
        var problem = ProblemExceptionHandler.ProblemOf(new BadHttpRequestException("Failed to read parameter."), "trace-1");

        Assert.Equal(Problems.Of(GeneralErrors.Malformed, "trace-1"), problem);
    }



    [Fact]
    public void ProblemOf_when_nobody_foresaw_the_failure_returns_the_unhandled_problem()
    {
        var problem = ProblemExceptionHandler.ProblemOf(new InvalidOperationException("the connection string is Server=db1"), "trace-1");

        Assert.Equal(Problems.Unhandled("trace-1"), problem);
    }



    [Fact]
    public async Task TryHandleAsync_when_called_writes_the_problem_and_reports_the_exception_handled()
    {
        var httpContext = new DefaultHttpContext { TraceIdentifier = "call-1" };
        httpContext.Response.Body = new MemoryStream();

        var handled = await new ProblemExceptionHandler().TryHandleAsync
        (
            httpContext,
            new ErrorCodeException(PreconditionErrors.Failed),
            CancellationToken.None
        );
        var problem = await ProblemBody.ReadAsync(httpContext);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status412PreconditionFailed, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(PreconditionErrors.Failed, ProblemExceptionHandler.TraceIdOf(httpContext)),
            problem
        );
    }



    [Fact]
    public void TraceIdOf_when_the_call_belongs_to_a_trace_returns_the_id_of_the_trace()
    {
        using var activity = new Activity("call");
        activity.Start();

        var traceId = ProblemExceptionHandler.TraceIdOf(new DefaultHttpContext { TraceIdentifier = "call-1" });

        Assert.Equal(activity.TraceId.ToString(), traceId);
    }



    [Fact]
    public void TraceIdOf_when_nothing_traces_the_call_returns_the_id_the_server_gave_it()
    {
        Activity.Current = null;

        var traceId = ProblemExceptionHandler.TraceIdOf(new DefaultHttpContext { TraceIdentifier = "call-1" });

        Assert.Equal("call-1", traceId);
    }
}
