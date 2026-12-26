using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Wolfgang.Barefoot.Contracts;
using Wolfgang.Barefoot.Core.Keys;

namespace Wolfgang.Barefoot.Api.Tests.Unit;

/// <summary>
/// The <c>406</c>, <c>413</c> and <c>415</c> the host answers with by itself leave with a problem
/// detail of their own code and keep their status (Barefoot#884).
/// </summary>
public sealed class BareStatusProblemsMediaTests
{
    public static TheoryData<int, string> Statuses { get; } = new()
    {
        { StatusCodes.Status406NotAcceptable, "request.not_acceptable" },
        { StatusCodes.Status413PayloadTooLarge, "request.too_large" },
        { StatusCodes.Status415UnsupportedMediaType, "request.unsupported_media_type" },
    };



    [Theory]
    [MemberData(nameof(Statuses))]
    public void CodeOf_when_the_status_is_one_of_the_media_statuses_returns_its_own_code(int status, string name)
    {
        var code = BareStatusProblems.CodeOf(status);

        Assert.NotNull(code);
        Assert.Equal(name, code.Name);
        Assert.Equal(status, code.Status);
    }



    [Theory]
    [MemberData(nameof(Statuses))]
    public async Task WriteAsync_when_the_status_is_one_of_the_media_statuses_writes_its_problem_and_keeps_the_status(int status, string name)
    {
        var httpContext = new DefaultHttpContext { TraceIdentifier = "call-1" };
        httpContext.Response.Body = new MemoryStream();
        httpContext.Response.StatusCode = status;

        var context = new StatusCodeContext(httpContext, new StatusCodePagesOptions(), _ => Task.CompletedTask);

        await BareStatusProblems.WriteAsync(context);
        await context.Next(httpContext);
        var problem = await ProblemBody.ReadAsync(httpContext);

        Assert.Equal(status, httpContext.Response.StatusCode);
        Assert.Equal
        (
            Problems.Of(ErrorCodes.Named(name)!, ProblemExceptionHandler.TraceIdOf(httpContext)),
            problem
        );
    }
}
