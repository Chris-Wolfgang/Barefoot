using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Concurrency;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Integration;

public sealed class ProblemExceptionHandlerTests
{
    private const string Route = "/api/v0/no-such-route";



    [Fact]
    public async Task TryHandleAsync_when_a_service_refused_answers_with_the_problem_of_its_code()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var failing = FailingWith(factory, new ErrorCodeException(PreconditionErrors.Failed));
        using var client = failing.CreateClient();

        using var response = await client.GetAsync(new Uri(Route, UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.PreconditionFailed, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(problem);
        Assert.NotEmpty(problem.TraceId);
        Assert.Equal
        (
            Problems.Of(PreconditionErrors.Failed, problem.TraceId),
            problem
        );
    }



    [Fact]
    public async Task TryHandleAsync_when_nobody_foresaw_the_failure_answers_500_with_the_trace_id_and_nothing_of_the_exception()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var failing = FailingWith(factory, new InvalidOperationException("the connection string is Server=db1"));
        using var client = failing.CreateClient();

        using var response = await client.GetAsync(new Uri(Route, UriKind.Relative));
        var body = await response.Content.ReadAsStringAsync();
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(ProblemWriter.ContentType, response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("db1", body, StringComparison.Ordinal);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Unhandled(problem.TraceId),
            problem
        );
    }



    [Fact]
    public async Task TryHandleAsync_when_the_host_could_not_read_the_request_answers_400_malformed()
    {
        await using var factory = new WebApplicationFactory<Program>();
        await using var failing = FailingWith(factory, new BadHttpRequestException("Failed to read parameter \"long id\" from route value \"abc\"."));
        using var client = failing.CreateClient();

        using var response = await client.GetAsync(new Uri(Route, UriKind.Relative));
        var problem = await response.Content.ReadFromJsonAsync(ContractsJson.Default.ProblemResponse);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(problem);
        Assert.Equal
        (
            Problems.Of(GeneralErrors.Malformed, problem.TraceId),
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



    /// <summary>
    /// The host with one thing added: a call no route answers ends in <paramref name="failure"/>.
    /// </summary>
    private static WebApplicationFactory<Program> FailingWith(WebApplicationFactory<Program> factory, Exception failure)
    {
        return factory.WithWebHostBuilder
        (
            builder => builder.ConfigureServices
            (
                services => services.AddSingleton<IStartupFilter>(new FailureAfterTheRoutes(failure))
            )
        );
    }



    /// <summary>
    /// Adds a last step to the host's own pipeline that throws, so the failure passes through
    /// everything the host put before it.
    /// </summary>
    private sealed class FailureAfterTheRoutes(Exception failure) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                next(app);
                app.Run(_ => throw failure);
            };
        }
    }
}
