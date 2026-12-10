using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Wolfgang.Barefoot.Api.Readiness;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.SystemStatus;
using Wolfgang.Barefoot.Data.Schema;
using Wolfgang.Barefoot.TestKit;

namespace Wolfgang.Barefoot.Api.Tests.Unit.Readiness;

public sealed class ReadinessProblemTests
{
    [Fact]
    public async Task Of_when_Ready_is_null()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromResult(Readinesses.Current));

        Assert.Null(ReadinessProblem.Of(readiness));
    }



    [Fact]
    public async Task ExecuteAsync_when_the_allowance_is_used_up_answers_503_and_retry_after_the_reset()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("monthly free allowance")));
        var httpContext = NewContext();

        await ReadinessProblem.Of(readiness)!.ExecuteAsync(httpContext);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, httpContext.Response.StatusCode);
        Assert.Equal("Sun, 01 Feb 2026 00:00:00 GMT", httpContext.Response.Headers.RetryAfter.ToString());
        Assert.Equal("application/problem+json", httpContext.Response.ContentType);
        Assert.Equal(DatabaseErrors.QuotaExhausted.Name, (await ProblemBody.ReadAsync(httpContext))!.Code);
    }



    [Fact]
    public async Task ExecuteAsync_when_the_database_cannot_be_reached_answers_503_without_retry_after()
    {
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(new InvalidOperationException("no route to host")));
        var httpContext = NewContext();

        await ReadinessProblem.Of(readiness)!.ExecuteAsync(httpContext);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, httpContext.Response.StatusCode);
        Assert.False(httpContext.Response.Headers.ContainsKey("Retry-After"));
        Assert.Equal(DatabaseErrors.Unavailable.Name, (await ProblemBody.ReadAsync(httpContext))!.Code);
    }



    [Fact]
    public async Task ExecuteAsync_when_the_database_is_unreachable_after_the_allowance_came_back_sets_no_retry_after()
    {
        var clock = TestClock.Create();
        var failures = new Queue<Exception>([new InvalidOperationException("monthly free allowance"), new InvalidOperationException("no route to host")]);
        var readiness = await Readinesses.AfterAsync(_ => Task.FromException<SchemaStatus>(failures.Dequeue()), clock);
        clock.Advance(TimeSpan.FromDays(31));
        await readiness.WaitUntilReadyAsync(CancellationToken.None);
        var httpContext = NewContext();

        await ReadinessProblem.Of(readiness)!.ExecuteAsync(httpContext);

        Assert.Equal(DatabaseErrors.Unavailable, ReadinessProblem.Of(readiness)!.Code);
        Assert.False(httpContext.Response.Headers.ContainsKey("Retry-After"));
    }



    [Fact]
    public void Of_when_never_asked_carries_waking()
    {
        var readiness = Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create());

        Assert.Equal(DatabaseErrors.Waking, ReadinessProblem.Of(readiness)!.Code);
    }



    [Fact]
    public void PopulateMetadata_when_called_lists_a_503_problem_detail()
    {
        var builder = new RouteEndpointBuilder(_ => Task.CompletedTask, RoutePatternFactory.Parse("/x"), 0);

        ReadinessProblem.PopulateMetadata(typeof(ReadinessProblemTests).GetMethod(nameof(PopulateMetadata_when_called_lists_a_503_problem_detail))!, builder);

        var produces = Assert.IsType<IProducesResponseTypeMetadata>(Assert.Single(builder.Metadata), exactMatch: false);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, produces.StatusCode);
        Assert.Equal(typeof(ProblemResponse), produces.Type);
        Assert.Equal(["application/problem+json"], produces.ContentTypes);
    }



    [Fact]
    public void Of_when_given_no_readiness_throws()
    {
        Assert.Throws<ArgumentNullException>("readiness", () => ReadinessProblem.Of(null!));
    }



    [Fact]
    public async Task ExecuteAsync_when_given_no_context_throws()
    {
        var readiness = Readinesses.New(_ => Task.FromResult(Readinesses.Current), TestClock.Create());

        await Assert.ThrowsAsync<ArgumentNullException>("httpContext", () => ReadinessProblem.Of(readiness)!.ExecuteAsync(null!));
    }



    [Fact]
    public void PopulateMetadata_when_given_no_builder_throws()
    {
        Assert.Throws<ArgumentNullException>("builder", () => ReadinessProblem.PopulateMetadata(null!, null!));
    }



    private static DefaultHttpContext NewContext()
    {
        return new DefaultHttpContext
        {
            Response = { Body = new MemoryStream() },
        };
    }
}
