using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

public sealed class ProblemWriterTests
{
    [Fact]
    public async Task WriteAsync_when_called_sets_the_status_and_media_type_and_writes_the_problem()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        var problem = Problems.Of(GeneralErrors.MethodNotAllowed, "trace-1");

        await ProblemWriter.WriteAsync(httpContext, problem, CancellationToken.None);

        Assert.Equal(problem.Status, httpContext.Response.StatusCode);
        Assert.StartsWith(ProblemWriter.ContentType, httpContext.Response.ContentType, StringComparison.Ordinal);
        Assert.Equal(problem, await ProblemBody.ReadAsync(httpContext));
    }
}
