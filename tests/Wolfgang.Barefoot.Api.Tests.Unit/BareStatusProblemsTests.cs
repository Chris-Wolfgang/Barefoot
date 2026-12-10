using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class BareStatusProblemsTests
{
    [Fact]
    public void CodeOf_when_the_status_is_400_returns_malformed()
    {
        Assert.Equal(GeneralErrors.Malformed, BareStatusProblems.CodeOf(StatusCodes.Status400BadRequest));
    }



    [Fact]
    public void CodeOf_when_the_status_is_401_returns_not_signed_in()
    {
        Assert.Equal(GeneralErrors.NotSignedIn, BareStatusProblems.CodeOf(StatusCodes.Status401Unauthorized));
    }



    [Fact]
    public void CodeOf_when_the_status_is_403_returns_forbidden()
    {
        Assert.Equal(GeneralErrors.Forbidden, BareStatusProblems.CodeOf(StatusCodes.Status403Forbidden));
    }



    [Fact]
    public void CodeOf_when_the_status_is_404_returns_no_such_route()
    {
        Assert.Equal(GeneralErrors.NoSuchRoute, BareStatusProblems.CodeOf(StatusCodes.Status404NotFound));
    }



    [Fact]
    public void CodeOf_when_the_status_is_405_returns_method_not_allowed()
    {
        Assert.Equal(GeneralErrors.MethodNotAllowed, BareStatusProblems.CodeOf(StatusCodes.Status405MethodNotAllowed));
    }



    [Fact]
    public void CodeOf_when_the_status_has_no_code_returns_null()
    {
        Assert.Null(BareStatusProblems.CodeOf(StatusCodes.Status418ImATeapot));
    }



    [Fact]
    public async Task WriteAsync_when_the_status_has_a_code_writes_its_problem()
    {
        var httpContext = new DefaultHttpContext { TraceIdentifier = "call-1" };
        httpContext.Response.Body = new MemoryStream();
        httpContext.Response.StatusCode = StatusCodes.Status404NotFound;

        await BareStatusProblems.WriteAsync
        (
            new StatusCodeContext(httpContext, new StatusCodePagesOptions(), NothingAfter)
        );
        var problem = await ProblemBody.ReadAsync(httpContext);

        Assert.Equal(StatusCodes.Status404NotFound, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NoSuchRoute, ProblemExceptionHandler.TraceIdOf(httpContext)),
            problem
        );
    }



    [Fact]
    public async Task WriteAsync_when_the_status_has_no_code_leaves_the_response_as_it_is()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = StatusCodes.Status418ImATeapot;

        await BareStatusProblems.WriteAsync
        (
            new StatusCodeContext(httpContext, new StatusCodePagesOptions(), NothingAfter)
        );
        await NothingAfter(httpContext);

        Assert.Equal(StatusCodes.Status418ImATeapot, httpContext.Response.StatusCode);
        Assert.Null(httpContext.Response.ContentType);
    }



    /// <summary>The end of a pipeline: nothing is left to do for the call.</summary>
    private static Task NothingAfter(HttpContext httpContext)
    {
        return httpContext.Response.HasStarted ? Task.FromException(new InvalidOperationException("The response has started.")) : Task.CompletedTask;
    }
}
