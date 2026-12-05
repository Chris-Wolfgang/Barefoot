using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class BareStatusProblemsTests
{
    [Fact]
    public async Task WriteAsync_when_no_route_answers_at_the_address_answers_404_no_such_route()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v0/no-such-route", UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.TraceId);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.NoSuchRoute, problem.TraceId),
            problem
        );
    }



    [Fact]
    public async Task WriteAsync_when_the_address_does_not_take_the_method_answers_405_method_not_allowed()
    {
        await using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync(new Uri("/api/v0/version", UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.MethodNotAllowed, problem.TraceId),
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
